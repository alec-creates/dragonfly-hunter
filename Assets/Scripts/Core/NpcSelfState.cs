namespace DragonflyHunter.Core
{
    /// <summary>
    /// The deciding NPC, as seen by <see cref="NpcBrain.Tick"/>.
    /// <see cref="IsLungeReady"/> is <see cref="MantisAmbushTracker.IsLungeReady"/>; other species leave it false.
    /// A strike is not attempted unless that flag is set, and only from the ambush state.
    /// </summary>
    public readonly struct NpcSelfState
    {
        public readonly int Id;
        /// <summary>0 means unaffiliated. A non-zero id is never targeted when the other bug shares it.</summary>
        public readonly int LineageId;
        public readonly SpeciesId Species;
        public readonly bool IsAlive;
        /// <summary>Mantis only: camouflage is full and the lunge cooldown has finished. Aerial strikes ignore this.</summary>
        public readonly bool IsLungeReady;
        /// <summary>When true, and the calm state is forage, the brain steers along the forage vector.</summary>
        public readonly bool HasForageBearing;
        public readonly float ForageX;
        public readonly float ForageY;
        public readonly float ForageZ;

        public NpcSelfState(
            int id,
            int lineageId,
            SpeciesId species,
            bool isAlive,
            bool isLungeReady,
            bool hasForageBearing,
            float forageX,
            float forageY,
            float forageZ)
        {
            Id = id;
            LineageId = lineageId;
            Species = species;
            IsAlive = isAlive;
            IsLungeReady = isLungeReady;
            HasForageBearing = hasForageBearing;
            ForageX = forageX;
            ForageY = forageY;
            ForageZ = forageZ;
        }
    }
}
