namespace DragonflyHunter.Core
{
    /// <summary>
    /// One life's climb through <see cref="GrowthStage"/>. A juvenile is a Nymph until it molts; the adult then earns growth
    /// points by hunting and by staying alive, and only ever moves up until the next life. Growing is presence, not power:
    /// a stage changes the body's size on screen and the HUD, never a stat. Plain C#, ticked by the body that is flown.
    /// </summary>
    public sealed class GrowthLifecycle
    {
        // Hunger already makes a dragonfly eat about six flies a minute, so a plain catch is worth little: skill and risk
        // decide the pace. An average hunter reaches Prime in 6 to 8 minutes and Apex Elder in 15 to 20
        // (GrowthPacingTests has the hunters this is worked out from).
        public const float FlyCatchPoints = 2f;
        /// <summary>A fly taken with a focused intercept is worth more than two that drifted into the basket.</summary>
        public const float InterceptCatchPoints = 5f;
        /// <summary>
        /// On top of the catch itself: rare prey is a rich meal, worth crossing the marsh for but still well under a kill.
        /// </summary>
        public const float RareCatchBonusPoints = 8f;
        /// <summary>Hunting something that bites back. A mantis lives on these alone.</summary>
        public const float BugKillPoints = 25f;
        /// <summary>Barely moves the bar: hiding for an hour is not a way to grow up.</summary>
        public const float SurvivalPointsPerSecond = 0.0625f;

        public const float PrimePoints = 220f;
        public const float ApexElderPoints = 550f;

        public GrowthStage Stage { get; private set; }
        public float Points { get; private set; }
        public bool IsAdult => Stage != GrowthStage.Nymph;

        /// <summary>0 to 1 toward the next stage. A Nymph shows none (its molt bar does that); an Apex Elder is full.</summary>
        public float Progress
        {
            get
            {
                switch (Stage)
                {
                    case GrowthStage.YoungAdult: return Points / PrimePoints;
                    case GrowthStage.Prime: return (Points - PrimePoints) / (ApexElderPoints - PrimePoints);
                    case GrowthStage.ApexElder: return 1f;
                    default: return 0f;
                }
            }
        }

        /// <summary>A new life: back to a Nymph with nothing earned.</summary>
        public void Reset()
        {
            Stage = GrowthStage.Nymph;
            Points = 0f;
        }

        /// <summary>The molt. Does nothing to a bug that is already an adult.</summary>
        public void BecomeAdult()
        {
            if (Stage == GrowthStage.Nymph) Stage = GrowthStage.YoungAdult;
        }

        public void RecordCatch(bool intercepted, bool rare = false) =>
            Earn((intercepted ? InterceptCatchPoints : FlyCatchPoints) + (rare ? RareCatchBonusPoints : 0f));

        public void RecordKill() => Earn(BugKillPoints);

        public void Survive(float deltaTime) => Earn(deltaTime * SurvivalPointsPerSecond);

        private void Earn(float points)
        {
            // The first test also drops a NaN step.
            if (!(points > 0f) || !IsAdult || Stage == GrowthStage.ApexElder) return;
            Points += points;
            if (Points >= ApexElderPoints) Stage = GrowthStage.ApexElder;
            else if (Points >= PrimePoints) Stage = GrowthStage.Prime;
        }

        public static string NameOf(GrowthStage stage)
        {
            switch (stage)
            {
                case GrowthStage.YoungAdult: return "Young Adult";
                case GrowthStage.Prime: return "Prime";
                case GrowthStage.ApexElder: return "Apex Elder";
                default: return "Nymph";
            }
        }

        /// <summary>How big the body looks at <paramref name="stage"/>, against its normal size. Colliders do not follow it.</summary>
        public static float ModelScale(GrowthStage stage)
        {
            switch (stage)
            {
                case GrowthStage.Nymph: return 0.9f;
                case GrowthStage.Prime: return 1.08f;
                case GrowthStage.ApexElder: return 1.15f;
                default: return 1f;
            }
        }
    }
}
