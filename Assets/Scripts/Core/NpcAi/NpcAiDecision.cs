namespace DragonflyHunter.Core
{
    /// <summary>What the NPC should do this tick. The owner moves the body; the brain never touches a transform.</summary>
    public readonly struct NpcAiDecision
    {
        public readonly NpcAiState State;
        public readonly bool HasTarget;
        /// <summary>0 when there is no target.</summary>
        public readonly int TargetId;
        public readonly NpcAiTargetReason TargetReason;
        /// <summary>Unit XZ heading, or <see cref="NpcDirection.Zero"/> to hold still. Always finite.</summary>
        public readonly NpcDirection Direction;
        /// <summary>0..1 share of top speed.</summary>
        public readonly float Urgency;
        public readonly bool WantsStrike;

        public NpcAiDecision(
            NpcAiState state,
            bool hasTarget,
            int targetId,
            NpcAiTargetReason targetReason,
            NpcDirection direction,
            float urgency,
            bool wantsStrike)
        {
            State = state;
            HasTarget = hasTarget;
            TargetId = hasTarget ? targetId : 0;
            TargetReason = hasTarget ? targetReason : NpcAiTargetReason.None;
            Direction = direction.IsFinite ? direction : NpcDirection.Zero;
            Urgency = NpcAiMath.Clamp01(urgency);
            WantsStrike = wantsStrike;
        }
    }
}
