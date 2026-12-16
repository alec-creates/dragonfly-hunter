namespace DragonflyHunter.Core
{
    /// <summary>
    /// One species' juvenile: the body a new life starts in, before it molts into the adult. Rows live in
    /// <see cref="JuvenileCatalog"/>, next to the species they belong to in <see cref="SpeciesCatalog"/>.
    /// </summary>
    public sealed class JuvenileDefinition
    {
        public SpeciesId Species;
        /// <summary>The species' first life stage (<see cref="SpeciesCatalog.TryGetFirstStage"/>).</summary>
        public LifeStageId Stage;
        /// <summary>Shown on the HUD, such as "Mantis nymph".</summary>
        public string Name;
        /// <summary>Where it lives, for the HUD and the docs, such as "the reeds".</summary>
        public string Habitat;
        /// <summary>
        /// True when other players see this juvenile in an online marsh, so the host spawns a networked copy of it.
        /// False keeps it on its own machine: the dragonfly nymph swims in a pond under the marsh, the moth larva in grass.
        /// </summary>
        public bool SharedOnline;
        /// <summary>True when it must be hidden in its habitat's cover to molt (the dragonfly nymph in the reeds).</summary>
        public bool MoltsInCover;
    }
}
