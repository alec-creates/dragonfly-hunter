namespace DragonflyHunter.Core
{
    /// <summary>How a save file turned out when it was read.</summary>
    public enum SaveLoadStatus
    {
        /// <summary>No file (or an empty one): a new game.</summary>
        Fresh,
        /// <summary>A current-version file, read as written.</summary>
        Loaded,
        /// <summary>An older file: the account was kept and a new lineage started.</summary>
        Upgraded,
        /// <summary>Unreadable or the wrong shape: a new game, with the bad file backed up.</summary>
        Corrupt,
        /// <summary>Written by a newer build: a new game, with the file backed up.</summary>
        Unsupported,
    }
}
