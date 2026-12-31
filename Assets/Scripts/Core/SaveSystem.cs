using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>What one generation chose, for the lineage history.</summary>
    [Serializable]
    public class GenerationRecord
    {
        public int Generation;
        public string MutationId;
        public string PartsBought;
    }

    /// <summary>The living lineage. Wiped when it dies.</summary>
    [Serializable]
    public class LineageData
    {
        public int Generation = 1;
        public int EvolutionPoints;
        /// <summary>Tiers bought in older versions, indexed by <see cref="EvolutionCatalog.Parts"/>. Nothing raises them now, but <see cref="Traits"/> still counts them.</summary>
        public int[] PartTiers = new int[4];
        public List<string> Mutations = new List<string>();
        public List<GenerationRecord> History = new List<GenerationRecord>();

        /// <summary>True between laying eggs and hatching the next generation.</summary>
        public bool AwaitingEvolution;
        /// <summary>The mutation offer older versions saved between generations. Never filled now; dropped as the next generation hatches.</summary>
        public List<string> PendingOffer = new List<string>();
        public string PartsBoughtThisGeneration = "";

        /// <summary>Mutation rerolls older versions paid for a clutch. No longer read or changed; kept so their saves round-trip.</summary>
        public int MutationRerolls;

        /// <summary>The mid-run perks older versions offered. No longer read or changed; kept so their saves round-trip.</summary>
        public string InstarPerkId = "";
        public bool InstarChosen;
        public string EmergencePerkId = "";
        public bool EmergenceChosen;

        /// <summary>
        /// The species this lineage plays, picked on Species Select before each life and kept through its molt. The next
        /// generation may pick another. Stored as an int so old saves load it as 0, Dragonfly.
        /// </summary>
        public int Species;
        /// <summary>False until the player picks the species for a new lineage. Old saves load this as false.</summary>
        public bool SpeciesChosen;
        /// <summary>
        /// Stable id for this lineage. Zero means unset: an old save (JsonUtility turns a missing int into 0),
        /// or a lineage object that has not been through <see cref="LineageIdentity.Ensure"/> or
        /// <see cref="LineageIdentity.StartNew"/>. Combat treats 0 as unaffiliated, so a player id is always
        /// positive once ensured. The same id stays across generations and a Keep-species pick.
        /// A new lineage replaces it.
        /// </summary>
        public int LineageId;
        /// <summary>
        /// Last chosen parts per species, from saves made while players picked parts (save version 3). Nothing reads it now; it
        /// stays so those files load whole.
        /// </summary>
        public List<SpeciesLoadoutRecord> PartLoadouts = new List<SpeciesLoadoutRecord>();

        public SpeciesId SpeciesId => (SpeciesId)Species;

        /// <summary>
        /// True when Species Select has to open before this lineage can be played: a brand-new lineage with no pick, or a
        /// saved one whose species players can no longer pick (<see cref="SpeciesCatalog.IsSelectable"/>).
        /// </summary>
        public bool NeedsSpeciesPick => !SpeciesCatalog.IsSelectable(SpeciesId) || (!SpeciesChosen && Generation <= 1);

        /// <summary>Records the pick for a new lineage. Callers save afterwards.</summary>
        public void ChooseSpecies(SpeciesId species)
        {
            Species = (int)species;
            SpeciesChosen = true;
        }
    }

    /// <summary>Everything written to disk: the current lineage plus progress that survives death.</summary>
    [Serializable]
    public class SaveData
    {
        /// <summary>
        /// The <see cref="SaveSystem.CurrentVersion"/> this file was written with. Files from before versioning have no
        /// field, which <c>JsonUtility</c> reads as 0, so load can tell an old file from a current one.
        /// </summary>
        public int Version;
        public LineageData Lineage = new LineageData();
        /// <summary>Meta currency earned when a lineage ends. New lineages start with bonus EP from it.</summary>
        public int GeneticMemory;
        public int BestGeneration;
        /// <summary>
        /// Rare mutation ids unlocked by an older version. Nothing adds to it now. Survives lineage death.
        /// Older lineage.json files omit this; load treats a missing list as empty.
        /// </summary>
        public List<string> UnlockedGenes = new List<string>();
        /// <summary>
        /// Permanent ecosystem account. Saves written before it omit this object, and load replaces null with a fresh one.
        /// </summary>
        public AccountProgressionData Account = new AccountProgressionData();
        /// <summary>The life that just ended, until the player continues past its recap card.</summary>
        public LifeRecap Recap = new LifeRecap();
    }

    /// <summary>Reads and writes <see cref="SaveData"/> as JSON in the player's persistent data folder.</summary>
    public static class SaveSystem
    {
        /// <summary>Bump when the save layout changes in a way an older file cannot be read into.</summary>
        public const int CurrentVersion = 3;

        /// <summary>
        /// Oldest version whose lineage still loads. Version 3 only added part records to the account, which
        /// <see cref="AccountProgressionData.Normalize"/> fills with defaults, so a version 2 lineage carries on.
        /// </summary>
        public const int OldestKeptLineageVersion = 2;

        private static string FilePath => Path.Combine(Application.persistentDataPath, "lineage.json");

        // The file the last load could neither read nor back up. Nothing is written over it until a later load succeeds.
        private static string protectedPath;

        /// <summary>True when the last load had to leave its file alone, so this session is not saved.</summary>
        public static bool IsSavingOff => protectedPath != null;

        /// <summary>
        /// Reads the save. A file that cannot be used is copied aside as <c>lineage.corrupt-*.json</c> before the clean
        /// save replaces it, so a bad load never destroys the player's data. A file that could not be read or copied aside
        /// is left alone, and this session is not saved.
        /// </summary>
        public static SaveLoadResult LoadWithReport() => LoadWithReport(FilePath, SaveFileBackup.TryCopyAside);

        /// <summary><see cref="LoadWithReport()"/> for any file. <paramref name="copyAside"/> returns false when it made no copy.</summary>
        public static SaveLoadResult LoadWithReport(string path, Func<string, bool> copyAside)
        {
            protectedPath = null;
            // A failed read is the disk's doing: the save itself may be fine.
            SaveLoadResult result = new FileSettingsStore(path).Read(out string json) == SettingsRead.Failed
                ? Reject(SaveLoadStatus.Unreadable, 0, "The save file could not be read.")
                : Parse(json?.TrimStart('\uFEFF'));

            bool unusable = result.Status == SaveLoadStatus.Corrupt || result.Status == SaveLoadStatus.Unsupported;
            if (result.Status == SaveLoadStatus.Unreadable || (unusable && !copyAside(path)))
            {
                protectedPath = path;
                Debug.LogWarning("Dragonfly Hunter: the save file is left as it is, so nothing is saved this session.");
            }
            if (result.Status != SaveLoadStatus.Fresh && result.Status != SaveLoadStatus.Loaded)
            {
                Save(result.Data, path);
                Debug.LogWarning($"Dragonfly Hunter: save {result.Status} (file version {result.FoundVersion}). {result.Detail}");
            }
            return result;
        }

        /// <summary>
        /// Turns save text into a playable <see cref="SaveData"/> without touching the disk. Never throws and never returns
        /// null data: anything unusable becomes a fresh save with the reason in <see cref="SaveLoadResult.Status"/>.
        /// </summary>
        public static SaveLoadResult Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return new SaveLoadResult(CreateFresh(), SaveLoadStatus.Fresh, 0, "");

            // JsonUtility accepts some broken text and returns defaults, so the outline is checked first.
            string trimmed = json.Trim();
            if (trimmed[0] != '{' || trimmed[trimmed.Length - 1] != '}')
                return Reject(SaveLoadStatus.Corrupt, 0, "The save is not a JSON object.");

            SaveData data;
            try
            {
                data = JsonUtility.FromJson<SaveData>(trimmed);
            }
            catch (Exception e)
            {
                return Reject(SaveLoadStatus.Corrupt, 0, e.Message);
            }

            if (data == null || data.Lineage == null || data.Lineage.PartTiers == null || data.Lineage.PartTiers.Length != 4)
                return Reject(SaveLoadStatus.Corrupt, 0, "The save has no usable lineage.");

            int found = data.Version;
            if (found > CurrentVersion)
                return Reject(SaveLoadStatus.Unsupported, found, $"The save was written by a newer version ({found}, this build reads {CurrentVersion}).");

            NormalizeAccount(data);
            if (found < OldestKeptLineageVersion)
            {
                // The lineage layout and recap flow changed: keep what outlives a lineage and start a new one.
                data.Lineage = new LineageData { EvolutionPoints = Math.Min(data.GeneticMemory, GameSession.MaxStartingBonus) };
                data.Recap = new LifeRecap();
                data.Version = CurrentVersion;
                LineageIdentity.Ensure(data.Lineage);
                return new SaveLoadResult(data, SaveLoadStatus.Upgraded, found, "Kept the account and started a new lineage.");
            }

            NormalizeLineage(data.Lineage);
            if (data.Recap == null) data.Recap = new LifeRecap();
            if (data.Recap.Cause == null) data.Recap.Cause = "";
            if (data.Recap.ExtractedVia == null) data.Recap.ExtractedVia = "";
            if (data.Recap.NewGenes == null) data.Recap.NewGenes = "";
            LineageIdentity.Ensure(data.Lineage);
            if (found < CurrentVersion)
            {
                data.Version = CurrentVersion;
                return new SaveLoadResult(data, SaveLoadStatus.Upgraded, found, "Kept the lineage.");
            }
            return new SaveLoadResult(data, SaveLoadStatus.Loaded, found, "");
        }

        /// <summary>False when nothing was written.</summary>
        public static bool Save(SaveData data) => Save(data, FilePath);

        /// <summary>Writes the save, unless the last load had to leave the file at <paramref name="path"/> alone. False when nothing was written.</summary>
        public static bool Save(SaveData data, string path)
        {
            if (data == null) return false;
            data.Version = CurrentVersion;
            // A new lineage object starts at 0. Minting here means a death still gets an id if the caller
            // forgot StartNew, and a real id is never replaced.
            if (data.Lineage != null)
                LineageIdentity.Ensure(data.Lineage);
            if (path == protectedPath) return false;
            // Written through a temp file, so a crash mid-write cannot leave half a save.
            if (new FileSettingsStore(path).TrySave(JsonUtility.ToJson(data, true))) return true;
            Debug.LogWarning("Dragonfly Hunter: couldn't write save.");
            return false;
        }

        /// <summary>Removes the save. Backups of bad files are kept.</summary>
        public static void Delete()
        {
            // The temp file first: a leftover one would be read as the save once that is gone.
            File.Delete(FilePath + ".tmp");
            File.Delete(FilePath);
        }

        private static SaveData CreateFresh()
        {
            var created = new SaveData { Version = CurrentVersion };
            LineageIdentity.Ensure(created.Lineage);
            return created;
        }

        private static SaveLoadResult Reject(SaveLoadStatus status, int foundVersion, string detail) =>
            new SaveLoadResult(CreateFresh(), status, foundVersion, detail);

        // JsonUtility leaves a missing list or nested object null instead of the field initializer.
        private static void NormalizeAccount(SaveData data)
        {
            if (data.UnlockedGenes == null) data.UnlockedGenes = new List<string>();
            if (data.Account == null) data.Account = new AccountProgressionData();
            AccountProgressionData.Normalize(data.Account);
        }

        private static void NormalizeLineage(LineageData lineage)
        {
            if (lineage.Mutations == null) lineage.Mutations = new List<string>();
            if (lineage.History == null) lineage.History = new List<GenerationRecord>();
            if (lineage.PendingOffer == null) lineage.PendingOffer = new List<string>();
            if (lineage.PartsBoughtThisGeneration == null) lineage.PartsBoughtThisGeneration = "";
            if (lineage.PartLoadouts == null) lineage.PartLoadouts = new List<SpeciesLoadoutRecord>();
            lineage.PartLoadouts.RemoveAll(record => record == null);
            for (int i = 0; i < lineage.PartLoadouts.Count; i++)
                if (lineage.PartLoadouts[i].PartIds == null) lineage.PartLoadouts[i].PartIds = new List<string>();
        }
    }
}
