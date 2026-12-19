using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// What a juvenile carries into its molt: the Adult Blueprint its player picked for the species (as the
    /// <see cref="BlueprintPayload"/> a spawn request sends, empty for the default model) and the checked parts build its
    /// stats come from (<see cref="GameSession.LocalBuild"/>). The juvenile is tinted from it, and the molt's adult spawn
    /// request is made from it, so the host spawns and replicates exactly the saved blueprint: the host's
    /// <see cref="BlueprintPayload.Validate"/> and <see cref="LoadoutCheck"/> give back the same payload and build.
    /// Read from the build store whenever the run loadout changes, never edited. Plain C#.
    /// </summary>
    public sealed class MoltHandoff
    {
        private readonly List<string> buildIds = new List<string>(PartCatalog.SlotCount);

        private MoltHandoff(SpeciesId species, CreatureBlueprint blueprint, string payload, PartBuild build)
        {
            Species = species;
            Blueprint = blueprint;
            Payload = payload ?? "";
            Build = build;
            build?.CopyPartIds(buildIds);
        }

        public SpeciesId Species { get; }

        /// <summary>The worn Adult Blueprint, or null for the species' default model.</summary>
        public CreatureBlueprint Blueprint { get; }

        /// <summary>The blueprint as a spawn request carries it, or empty for the default model.</summary>
        public string Payload { get; }

        /// <summary>The checked build the adult's stats come from.</summary>
        public PartBuild Build { get; }

        /// <summary>The build's part ids in slot order, as a spawn request carries them.</summary>
        public IReadOnlyList<string> BuildIds => buildIds;

        public bool HasBlueprint => Payload.Length > 0;

        /// <summary>
        /// The juvenile's tint (<see cref="JuvenileTint.Pack"/>): the blueprint's body colours, or
        /// <see cref="JuvenileTint.None"/> for the default model, which keeps the species' own colours.
        /// </summary>
        public ulong Tint => HasBlueprint ? JuvenileTint.Pack(Blueprint.BodyBaseColor, Blueprint.BodyAccentColor) : JuvenileTint.None;

        /// <summary>
        /// The handoff for a life of <paramref name="species"/>: whatever <paramref name="store"/> says it wears
        /// (<see cref="BlueprintRunLoadout.TryLoadWearable"/>) and <paramref name="build"/>, the run's checked build.
        /// <paramref name="problem"/> says why a picked blueprint falls back to the default model, else empty.
        /// </summary>
        public static MoltHandoff Capture(CreatureBuildStore store, SpeciesId species, PartBuild build, out string problem)
        {
            BlueprintRunLoadout.TryLoadWearable(store, species, out CreatureBlueprint worn, out string payload, out problem);
            if (worn != null && worn.Species != species)
            {
                worn = null;
                payload = "";
            }
            return new MoltHandoff(species, worn, payload, build);
        }

        /// <summary>The default model with <paramref name="build"/>, for a life with no build store to read.</summary>
        public static MoltHandoff Default(SpeciesId species, PartBuild build) => new MoltHandoff(species, null, "", build);

        /// <summary>True when this handoff still describes a life of <paramref name="species"/> playing <paramref name="build"/>.</summary>
        public bool Matches(SpeciesId species, PartBuild build) => Species == species && ReferenceEquals(Build, build);
    }
}
