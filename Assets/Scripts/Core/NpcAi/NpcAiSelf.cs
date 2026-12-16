namespace DragonflyHunter.Core
{
    /// <summary>What the brain's owner reports about its own bug each tick.</summary>
    public readonly struct NpcAiSelf
    {
        public readonly int Id;
        /// <summary>0 means unaffiliated; a shared non-zero lineage is never prey, threat or intruder.</summary>
        public readonly int LineageId;
        public readonly NpcBugKind Kind;
        public readonly NpcPlanePoint Position;
        public readonly bool IsAlive;
        /// <summary>0 full to 1 starving. NaN reads as sated; out-of-range values clamp.</summary>
        public readonly float Hunger;
        /// <summary>Mantis lunge is ready. Other kinds ignore it.</summary>
        public readonly bool IsAmbushReady;

        public NpcAiSelf(int id, int lineageId, NpcBugKind kind, NpcPlanePoint position, bool isAlive, float hunger, bool isAmbushReady)
        {
            Id = id;
            LineageId = lineageId;
            Kind = kind;
            Position = position;
            IsAlive = isAlive;
            Hunger = NpcAiMath.Clamp01(hunger);
            IsAmbushReady = isAmbushReady;
        }
    }
}
