namespace DragonflyHunter.Core
{
    /// <summary>How a save file turned out when it was read.</summary>
    public enum SaveLoadStatus
    {
        /// <summary>No file (or an empty one): a new game.</summary>
        Fresh,
        /// <summary>A current-version file, read as written.</summary>
        Loaded,
        /// <summary>
        /// An older file brought up to date. Before version 2 only what outlives a lineage was kept and a new one started;
        /// from version 2 the lineage is kept too and newer fields take their defaults.
        /// </summary>
        Upgraded,
        /// <summary>Unreadable or the wrong shape: a new game, with the bad file backed up.</summary>
        Corrupt,
        /// <summary>Written by a newer build: a new game, with the file backed up.</summary>
        Unsupported,
        /// <summary>The file is there but could not be read (locked, say): a new game that is never saved, so the file stays as it is.</summary>
        Unreadable,
    }
}
