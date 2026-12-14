namespace DragonflyHunter.Core
{
    /// <summary>
    /// One other bug the NPC can see this tick. The caller fills it from the marsh;
    /// invalid rows are skipped rather than thrown, matching <see cref="PredationRules"/>.
    /// </summary>
    public readonly struct NearbyBugSnapshot
    {
        public readonly int Id;
        /// <summary>0 means unaffiliated. NPC backfill uses 0 so predators still hunt other NPCs.</summary>
        public readonly int LineageId;
        public readonly SpeciesId Species;
        /// <summary>Metres from the deciding NPC. Negative is treated as contact. NaN and infinity are ignored.</summary>
        public readonly float Distance;
        /// <summary>
        /// Metres per second by which the gap is shrinking. Positive when this bug is getting closer.
        /// NaN counts as zero. The glue derives it from the two velocities; this layer has no transform.
        /// </summary>
        public readonly float ClosingSpeed;
        /// <summary>False for an NPC.</summary>
        public readonly bool IsPlayer;
        public readonly bool IsAlive;
        /// <summary>Charged ambush. Only species that require an ambush get the threat bonus.</summary>
        public readonly bool AmbushReady;
        /// <summary>From the deciding NPC toward this bug. Need not be unit length.</summary>
        public readonly float DirectionX;
        public readonly float DirectionY;
        public readonly float DirectionZ;

        public NearbyBugSnapshot(
            int id,
            int lineageId,
            SpeciesId species,
            float distance,
            float closingSpeed,
            bool isPlayer,
            bool isAlive,
            bool ambushReady,
            float directionX,
            float directionY,
            float directionZ)
        {
            Id = id;
            LineageId = lineageId;
            Species = species;
            Distance = distance;
            ClosingSpeed = closingSpeed;
            IsPlayer = isPlayer;
            IsAlive = isAlive;
            AmbushReady = ambushReady;
            DirectionX = directionX;
            DirectionY = directionY;
            DirectionZ = directionZ;
        }
    }
}
