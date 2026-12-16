namespace DragonflyHunter.Core
{
    /// <summary>What touching a hazard plant does to one bug this time: damage, a hold, and a slow. All zero means nothing.</summary>
    public readonly struct HazardContact
    {
        public readonly float Damage;
        public readonly float HoldSeconds;
        public readonly float SlowSeconds;
        public readonly float SlowScale;
        public readonly float RegrabSeconds;

        public HazardContact(float damage, float holdSeconds, float slowSeconds, float slowScale, float regrabSeconds)
        {
            Damage = damage > 0f ? damage : 0f;
            HoldSeconds = holdSeconds > 0f ? holdSeconds : 0f;
            SlowSeconds = slowSeconds > 0f ? slowSeconds : 0f;
            SlowScale = slowScale < 0.1f ? 0.1f : slowScale > 1f ? 1f : slowScale;
            RegrabSeconds = regrabSeconds > 0f ? regrabSeconds : 0f;
        }

        public bool Hurts => Damage > 0f;
        public bool Holds => HoldSeconds > 0f;
        public bool Slows => SlowSeconds > 0f && SlowScale < 1f;
        public bool HasStatus => Holds || Slows;
        public bool IsNothing => !Hurts && !HasStatus;
    }
}
