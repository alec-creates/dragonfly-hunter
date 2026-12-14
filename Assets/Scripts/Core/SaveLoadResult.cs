namespace DragonflyHunter.Core
{
    /// <summary>The save to play with, and what happened while reading it. <see cref="Data"/> is never null.</summary>
    public sealed class SaveLoadResult
    {
        public SaveLoadResult(SaveData data, SaveLoadStatus status, int foundVersion, string detail)
        {
            Data = data;
            Status = status;
            FoundVersion = foundVersion;
            Detail = detail ?? "";
        }

        public SaveData Data { get; }
        public SaveLoadStatus Status { get; }
        /// <summary>The <see cref="SaveData.Version"/> in the file; 0 for an old file, a missing file, or one that could not be read.</summary>
        public int FoundVersion { get; }
        public string Detail { get; }
    }
}
