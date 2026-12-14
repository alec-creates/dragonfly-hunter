namespace DragonflyHunter.Core
{
    /// <summary>
    /// One tick of NPC behaviour. <see cref="HasTarget"/> is the only "no target" signal:
    /// a live bug may use id 0, so 0 is not a sentinel.
    /// </summary>
    public readonly struct NpcDecision
    {
        public readonly NpcBehaviorState State;
        public readonly NpcIntent Intent;
        public readonly bool HasTarget;
        public readonly int TargetId;
        public readonly NpcDirection Direction;
        /// <summary>0 is ignore the move, 1 is commit it. Already clamped.</summary>
        public readonly float Urgency;
        /// <summary>
        /// True when <see cref="HasTarget"/> and the target is a same-species rival the cannibal rules accepted.
        /// Food-chain prey stays false. The brain still does not apply the bite.
        /// </summary>
        public readonly bool IsCannibalTarget;

        public NpcDecision(
            NpcBehaviorState state,
            NpcIntent intent,
            bool hasTarget,
            int targetId,
            NpcDirection direction,
            float urgency,
            bool isCannibalTarget = false)
        {
            State = state;
            Intent = intent;
            HasTarget = hasTarget;
            TargetId = hasTarget ? targetId : 0;
            Direction = direction.IsFinite ? direction : NpcDirection.Zero;
            if (float.IsNaN(urgency) || urgency < 0f) urgency = 0f;
            if (urgency > 1f) urgency = 1f;
            Urgency = urgency;
            IsCannibalTarget = hasTarget && isCannibalTarget;
        }
    }
}
