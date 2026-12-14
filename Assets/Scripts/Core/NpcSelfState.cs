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
        /// <summary>
        /// Only an <see cref="LifeStageId.Adult"/> starts a same-species hunt. Omitted callers stay a larva,
        /// so a brain ticked the old way never opens a cannibal fight.
        /// </summary>
        public readonly LifeStageId Stage;
        /// <summary>Instar within <see cref="Stage"/>. Compared with the rival's instar.</summary>
        public readonly int Instar;
        /// <summary>
        /// Hatch protection still left, in seconds. Above zero, or non-finite, this adult will not start a cannibal fight.
        /// </summary>
        public readonly float SpawnProtectionRemaining;
        /// <summary>
        /// Fraction of a full stomach still left, matching <c>DragonflyHunger.Normalized</c>: 1 is full, 0 is empty.
        /// NaN means the host did not report it, which counts as sated so hunger cannot widen the hunt.
        /// </summary>
        public readonly float FoodFraction;

        public NpcSelfState(
            int id,
            int lineageId,
            SpeciesId species,
            bool isAlive,
            bool isLungeReady,
            bool hasForageBearing,
            float forageX,
            float forageY,
            float forageZ,
            LifeStageId stage = LifeStageId.Larva,
            int instar = 0,
            float spawnProtectionRemaining = 0f,
            float foodFraction = float.NaN)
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
            Stage = stage;
            Instar = instar;
            SpawnProtectionRemaining = spawnProtectionRemaining;
            FoodFraction = foodFraction;
        }
    }
}
