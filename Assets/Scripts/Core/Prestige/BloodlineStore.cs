using System;
using System.IO;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Keeps the <see cref="BloodlineProgress"/> in its own JSON file beside the player settings, so the lineage save and
    /// its version stay as they are. A missing or corrupt file loads as a fresh bloodline; a corrupt one is copied aside
    /// first. A file that is there but could not be read (locked, say) or copied aside also plays as a fresh one, but is
    /// then never written over. A file from a newer build is not written over either: it plays with what this build knows of it.
    /// </summary>
    public sealed class BloodlineStore
    {
        public const string FileName = "bloodline.json";

        private readonly ISettingsStore store;
        private readonly string backUpPath;
        private bool writesBlocked;

        /// <summary>True when the last load had to leave the file alone, so the bloodline is not saved this session.</summary>
        public bool IsSavingOff => writesBlocked;

        /// <summary>True when that is because a newer build wrote the file.</summary>
        public bool IsNewer { get; private set; }

        /// <summary><paramref name="backUpPath"/> is the file to copy aside when it is corrupt; null when the store has none.</summary>
        public BloodlineStore(ISettingsStore store, string backUpPath = null)
        {
            this.store = store ?? throw new ArgumentNullException(nameof(store));
            this.backUpPath = backUpPath;
        }

        /// <summary>The game's store, under Application.persistentDataPath.</summary>
        public static BloodlineStore AtPersistentData() => AtPath(Path.Combine(Application.persistentDataPath, FileName));

        public static BloodlineStore AtPath(string path) => new BloodlineStore(new FileSettingsStore(path), path);

        public BloodlineProgress Load()
        {
            SettingsRead read = store.Read(out string json);
            writesBlocked = read == SettingsRead.Failed;
            IsNewer = false;
            BloodlineData data = null;
            // An empty file holds nothing worth a copy.
            if (read == SettingsRead.Found && !string.IsNullOrWhiteSpace(json))
            {
                data = Parse(json);
                IsNewer = data != null && data.Version > BloodlineData.CurrentVersion;
                writesBlocked = IsNewer;
                if (data == null && backUpPath != null)
                {
                    writesBlocked = !SaveFileBackup.TryCopyAside(backUpPath);
                    // Replaced at once, or every launch until the next save would copy the same broken file again.
                    if (!writesBlocked) store.TrySave(JsonUtility.ToJson(new BloodlineData(), true));
                }
            }
            if (writesBlocked)
                Debug.LogWarning("Dragonfly Hunter: the bloodline file is left as it is, so the bloodline is not saved this session.");
            return new BloodlineProgress(data);
        }

        /// <summary>False when nothing was written.</summary>
        public bool Save(BloodlineProgress progress) =>
            progress != null && !writesBlocked && store.TrySave(JsonUtility.ToJson(progress.Data, true));

        /// <summary>Null when the text is not a bloodline.</summary>
        private static BloodlineData Parse(string json)
        {
            // JsonUtility can accept a file that was cut short.
            if (!json.TrimEnd().EndsWith("}", StringComparison.Ordinal)) return null;
            try
            {
                return JsonUtility.FromJson<BloodlineData>(json);
            }
            catch (ArgumentException)
            {
                return null;
            }
        }
    }
}
