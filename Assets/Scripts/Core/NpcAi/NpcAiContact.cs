namespace DragonflyHunter.Core
{
    /// <summary>One other bug the brain can see this tick. Rows the brain cannot use are skipped, not rejected.</summary>
    public readonly struct NpcAiContact
    {
        public readonly int Id;
        public readonly int LineageId;
        public readonly NpcBugKind Kind;
        public readonly NpcPlanePoint Position;
        /// <summary>Only a flag: players are treated like any other bug of their kind.</summary>
        public readonly bool IsPlayer;
        public readonly bool IsAlive;
        /// <summary>
        /// <see cref="BugVisibility"/> of this bug, at least <see cref="BugVisibility.Floor"/>. Scales the ranges the brain
        /// first notices it from (prey, threat, intruder); a bug already being chased is tracked at its real distance.
        /// </summary>
        public readonly float Visibility;
        /// <summary>Speed in m/s at which it closes on the deciding bug; negative when it moves away.</summary>
        public readonly float ClosingSpeed;
        /// <summary>Its own share of that: how fast it flies at the deciding bug, in m/s, whatever the deciding bug does.</summary>
        public readonly float ApproachSpeed;
        /// <summary>It is resting: perched, or barely moving. An ambusher creeps right up to it instead of waiting for it to come.</summary>
        public readonly bool IsStill;
        /// <summary>Its combat profile, for the cannibal rules. <see cref="NpcAiCombat.Unknown"/> when it has none.</summary>
        public readonly NpcAiCombat Combat;

        public NpcAiContact(int id, int lineageId, NpcBugKind kind, NpcPlanePoint position, bool isPlayer, bool isAlive)
            : this(id, lineageId, kind, position, isPlayer, isAlive, 1f, 0f, NpcAiCombat.Unknown)
        {
        }

        public NpcAiContact(
            int id,
            int lineageId,
            NpcBugKind kind,
            NpcPlanePoint position,
            bool isPlayer,
            bool isAlive,
            float visibility,
            float closingSpeed,
            in NpcAiCombat combat,
            float approachSpeed = 0f,
            bool isStill = false)
        {
            Id = id;
            LineageId = lineageId;
            Kind = kind;
            Position = position;
            IsPlayer = isPlayer;
            IsAlive = isAlive;
            Visibility = float.IsNaN(visibility) || float.IsInfinity(visibility) ? 1f
                : visibility < BugVisibility.Floor ? BugVisibility.Floor : visibility;
            ClosingSpeed = NpcAiMath.IsFinite(closingSpeed) ? closingSpeed : 0f;
            ApproachSpeed = NpcAiMath.IsFinite(approachSpeed) ? approachSpeed : 0f;
            IsStill = isStill;
            Combat = combat;
        }
    }
}
