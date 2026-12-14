using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The object the settings screen should keep. It loads once, exposes <see cref="Current"/>,
    /// and writes the store when those settings change. A missing file starts from defaults.
    /// Corrupt JSON starts from defaults and is replaced on the next edit.
    /// A store that cannot be read at all keeps the defaults in memory and does not overwrite the file
    /// until <see cref="TrySave"/> succeeds, so a locked file is not wiped by moving a slider.
    /// </summary>
    public sealed class PlayerSettingsRepository
    {
        public enum LoadStatus
        {
            Missing = 0,
            Restored = 1,
            Unreadable = 2,
        }

        private readonly ISettingsStore store;
        private bool writesBlocked;

        private PlayerSettingsRepository(ISettingsStore store, PlayerSettings current, LoadStatus status, bool writesBlocked)
        {
            this.store = store;
            Current = current;
            Status = status;
            this.writesBlocked = writesBlocked;
            LastSaveSucceeded = !writesBlocked;
            Current.Changed += HandleChanged;
        }

        public PlayerSettings Current { get; }

        public LoadStatus Status { get; }

        /// <summary>False after a failed write, or when load could not read the store. True again after a successful <see cref="TrySave"/>.</summary>
        public bool LastSaveSucceeded { get; private set; }

        /// <summary>Raised after <see cref="Current"/> changes and the save attempt has finished.</summary>
        public event Action Changed;

        public static PlayerSettingsRepository Load(ISettingsStore store)
        {
            if (store == null) throw new ArgumentNullException(nameof(store));
            SettingsRead read = store.Read(out string json);
            if (read == SettingsRead.Missing)
                return new PlayerSettingsRepository(store, PlayerSettings.CreateDefault(), LoadStatus.Missing, false);
            if (read == SettingsRead.Failed)
                return new PlayerSettingsRepository(store, PlayerSettings.CreateDefault(), LoadStatus.Unreadable, true);
            if (PlayerSettings.TryFromJson(json, out PlayerSettings loaded))
                return new PlayerSettingsRepository(store, loaded, LoadStatus.Restored, false);
            return new PlayerSettingsRepository(store, PlayerSettings.CreateDefault(), LoadStatus.Unreadable, false);
        }

        public bool TrySave()
        {
            LastSaveSucceeded = store.TrySave(Current.ToJson());
            if (LastSaveSucceeded) writesBlocked = false;
            return LastSaveSucceeded;
        }

        private void HandleChanged()
        {
            if (!writesBlocked) TrySave();
            else LastSaveSucceeded = false;
            Changed?.Invoke();
        }
    }
}
