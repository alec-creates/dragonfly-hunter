namespace DragonflyHunter.Core
{
    /// <summary>
    /// One choice on the pre-hatch loadout picker: the species' default model (empty <see cref="Key"/>) or a saved
    /// Creature Editor build of that species, with what its placed parts map to as a slot build.
    /// </summary>
    public readonly struct BlueprintLoadoutOption
    {
        public BlueprintLoadoutOption(string key, string name, int partCount, PartBuild build)
        {
            Key = key ?? "";
            Name = name ?? "";
            PartCount = partCount;
            Build = build;
        }

        /// <summary>The build's <see cref="CreatureBuildStore"/> key, or empty for the default model.</summary>
        public string Key { get; }

        /// <summary>What the player named it ("Default" for the default model).</summary>
        public string Name { get; }

        /// <summary>Parts placed on the body, mirrored copies included (0 for the default model).</summary>
        public int PartCount { get; }

        /// <summary>The checked slot build this choice plays with: the stats every machine uses.</summary>
        public PartBuild Build { get; }

        public bool IsDefault => Key.Length == 0;
    }
}
