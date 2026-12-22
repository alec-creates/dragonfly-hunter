using System;
using System.IO;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Keeps the <see cref="BloodlineProgress"/> in its own JSON file beside the player settings, so the lineage save and
    /// its version stay as they are. A missing or corrupt file loads as a fresh bloodline. A file that is there but could
    /// not be read (locked, say) also plays as a fresh one, but is then never written over.
    /// </summary>
    public sealed class BloodlineStore
    {
        public const string FileName = "bloodline.json";

        private readonly ISettingsStore store;
        private bool unreadable;

        public BloodlineStore(ISettingsStore store) => this.store = store ?? throw new ArgumentNullException(nameof(store));

        /// <summary>The game's store, under Application.persistentDataPath.</summary>
        public static BloodlineStore AtPersistentData() =>
            new BloodlineStore(new FileSettingsStore(Path.Combine(Application.persistentDataPath, FileName)));

        public BloodlineProgress Load()
        {
            SettingsRead read = store.Read(out string json);
            unreadable = read == SettingsRead.Failed;
            return new BloodlineProgress(read == SettingsRead.Found ? Parse(json) : null);
        }

        /// <summary>False when nothing was written.</summary>
        public bool Save(BloodlineProgress progress) =>
            progress != null && !unreadable && store.TrySave(JsonUtility.ToJson(progress.Data, true));

        private static BloodlineData Parse(string json)
        {
            try
            {
                return JsonUtility.FromJson<BloodlineData>(json);
            }
            catch (ArgumentException)
            {
                // Not JSON: a fresh bloodline, like a missing file.
                return null;
            }
        }
    }
}
