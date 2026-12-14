namespace DragonflyHunter.Core
{
    /// <summary>Settings store that keeps one document in memory. EditMode tests use this instead of a disk.</summary>
    public sealed class InMemorySettingsStore : ISettingsStore
    {
        private string json;

        public InMemorySettingsStore()
        {
        }

        public InMemorySettingsStore(string initialJson)
        {
            json = initialJson;
        }

        public int SaveCount { get; private set; }

        public bool HasDocument => json != null;

        public SettingsRead Read(out string json)
        {
            if (this.json == null)
            {
                json = null;
                return SettingsRead.Missing;
            }
            json = this.json;
            return SettingsRead.Found;
        }

        public bool TrySave(string json)
        {
            if (string.IsNullOrEmpty(json)) return false;
            this.json = json;
            SaveCount++;
            return true;
        }
    }
}
