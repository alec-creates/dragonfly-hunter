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
        public int[] PartTiers = new int[4];
        public List<string> Mutations = new List<string>();
        public List<GenerationRecord> History = new List<GenerationRecord>();

        /// <summary>True between laying eggs and hatching the next generation.</summary>
        public bool AwaitingEvolution;
        /// <summary>The three mutations on offer. Saved so quitting can't reroll them.</summary>
        public List<string> PendingOffer = new List<string>();
        public string PartsBoughtThisGeneration = "";

        /// <summary>Free mutation rerolls earned from a clutch. Spent on the evolution screen. Old saves load this as 0.</summary>
        public int MutationRerolls;

        /// <summary>Temporary instar perk id. Empty on old saves, which simply have no mid-run perk.</summary>
        public string InstarPerkId = "";
        public bool InstarChosen;
        /// <summary>Temporary emergence perk id for the adult flight. Empty on old saves.</summary>
        public string EmergencePerkId = "";
        public bool EmergenceChosen;

        /// <summary>
        /// The species this lineage plays, picked when the lineage starts (in the larva stage) and kept through
        /// molting and every hatch. Stored as an int so old saves load it as 0, Dragonfly.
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

        public SpeciesId SpeciesId => (SpeciesId)Species;

        /// <summary>Records the pick for a new lineage. Callers save afterwards.</summary>
        public void ChooseSpecies(SpeciesId species)
        {
            Species = (int)species;
            SpeciesChosen = true;
        }

        public int TierOf(BodyPart part) => PartTiers[(int)part];
    }

    /// <summary>Everything written to disk: the current lineage plus progress that survives death.</summary>
    [Serializable]
    public class SaveData
    {
        public LineageData Lineage = new LineageData();
        /// <summary>Meta currency earned when a lineage ends. New lineages start with bonus EP from it.</summary>
        public int GeneticMemory;
        public int BestGeneration;
        /// <summary>
        /// Rare mutation ids discovered by eating rare prey. Survives lineage death.
        /// Older lineage.json files omit this; load treats a missing list as empty.
        /// </summary>
        public List<string> UnlockedGenes = new List<string>();
        /// <summary>
        /// Permanent ecosystem account (unlocked species, Eco-Points, power-tree nodes).
        /// Saves written before that account omit this object. Load replaces null with a fresh account,
        /// and starter species stay unlocked when the bought-species list is empty, so an old lineage.json still plays.
        /// </summary>
        public AccountProgressionData Account = new AccountProgressionData();
    }

    /// <summary>Reads and writes <see cref="SaveData"/> as JSON in the player's persistent data folder.</summary>
    public static class SaveSystem
    {
        private static string FilePath => Path.Combine(Application.persistentDataPath, "lineage.json");

        public static SaveData Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    SaveData data = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath));
                    if (data != null && data.Lineage != null && data.Lineage.PartTiers != null && data.Lineage.PartTiers.Length == 4)
                    {
                        // JsonUtility leaves a missing list or nested object null instead of the field initializer.
                        if (data.UnlockedGenes == null) data.UnlockedGenes = new List<string>();
                        if (data.Account == null) data.Account = new AccountProgressionData();
                        AccountProgressionData.Normalize(data.Account);
                        // A missing lineage id is 0. Mint one and write it back so the next load keeps the same family.
                        if (LineageIdentity.Ensure(data.Lineage)) Save(data);
                        return data;
                    }
                }
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Dragonfly Hunter: couldn't read save, starting fresh. {e.Message}");
            }

            SaveData created = new SaveData();
            LineageIdentity.Ensure(created.Lineage);
            return created;
        }

        public static void Save(SaveData data)
        {
            // A new lineage object starts at 0. Minting here means a death still gets an id if the caller
            // forgot StartNew, and a real id is never replaced.
            if (data != null && data.Lineage != null)
                LineageIdentity.Ensure(data.Lineage);
            try
            {
                File.WriteAllText(FilePath, JsonUtility.ToJson(data, true));
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Dragonfly Hunter: couldn't write save. {e.Message}");
            }
        }

        public static void Delete()
        {
            if (File.Exists(FilePath)) File.Delete(FilePath);
        }
    }
}
