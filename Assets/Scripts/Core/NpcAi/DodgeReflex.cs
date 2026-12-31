namespace DragonflyHunter.Core
{
    /// <summary>
    /// An evasive bug's answer to a dash: a short sidestep when something rushes it, then a cooldown with no answer at all.
    /// Only a dash is fast enough to set it off, so a stalker who flies in never does, however fast the bug itself is going. It is beatable twice
    /// over: a dash from close by lands before the sidestep has carried the bug clear, and a second dash inside the cooldown
    /// meets no dodge. The sidestep goes to whichever side leads home, so it can be read in advance.
    /// </summary>
    public sealed class DodgeReflex
    {
        /// <summary>
        /// The attacker's own speed at the bug, in m/s, that reads as a dash. An upgraded cruise stays well under it; a dash
        /// (26) and an intercept (34 on average, faster off the mark, slow only once past its meeting point) are over it.
        /// </summary>
        public const float RushSpeed = 20f;
        /// <summary>Metres within which a rush is noticed.</summary>
        public const float NoticeRange = 10f;
        public const float DodgeSeconds = 0.35f;
        /// <summary>Seconds from the start of one dodge until the next is possible.</summary>
        public const float CooldownSeconds = 2.5f;

        private float dodgeLeft;
        private float cooldownLeft;

        public bool IsDodging => dodgeLeft > 0f;
        public bool IsReady => cooldownLeft <= 0f;
        /// <summary>The way the current dodge goes, fixed when it starts.</summary>
        public NpcDirection Direction { get; private set; }

        public static bool IsRush(float approachSpeed, float distanceSqr) =>
            approachSpeed >= RushSpeed && distanceSqr <= NoticeRange * NoticeRange;

        public void Tick(float deltaTime)
        {
            if (dodgeLeft > 0f) dodgeLeft -= deltaTime;
            if (cooldownLeft > 0f) cooldownLeft -= deltaTime;
        }

        /// <summary>Starts a dodge across the line to the attacker. False while the last one is still cooling down.</summary>
        public bool TryStart(NpcDirection toAttacker, NpcDirection toHome)
        {
            if (!IsReady) return false;
            float left = toAttacker.X * toHome.Z - toAttacker.Z * toHome.X;
            Direction = left >= 0f
                ? new NpcDirection(-toAttacker.Z, 0f, toAttacker.X)
                : new NpcDirection(toAttacker.Z, 0f, -toAttacker.X);
            dodgeLeft = DodgeSeconds;
            cooldownLeft = CooldownSeconds;
            return true;
        }
    }
}
