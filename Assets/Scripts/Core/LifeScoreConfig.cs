using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Turns a finished <see cref="LifeRecord"/> into Eco-Points at the death screen.
    /// Egg count uses the same cap as <see cref="LifeEssenceRules.MaxCountedEggs"/> so a clutch
    /// cannot be worth more eggs here than the account already counts. The points themselves are separate:
    /// this score is the marsh recap, not a second call to <see cref="AccountProgressionService.RecordLifeCompleted"/>.
    /// </summary>
    public sealed class LifeScoreConfig
    {
        public const float DefaultSecondsPerPoint = 12f;
        public const int DefaultMaxTimePoints = 15;
        public const int DefaultLarvaPoints = 2;
        public const int DefaultNymphPoints = 5;
        public const int DefaultAdultPoints = 12;
        public const int DefaultPointsPerInstar = 1;
        public const int DefaultMaxInstarPoints = 4;
        public const float DefaultDamageDealtPerPoint = 40f;
        public const int DefaultMaxDamageDealtPoints = 6;
        public const float DefaultDamageTakenPerPoint = 50f;
        public const int DefaultMaxDamageTakenPoints = 3;
        public const int DefaultPointsPerEgg = 3;
        public const int DefaultMaxCountedEggs = 8;

        public LifeScoreConfig(
            float secondsPerPoint,
            int maxTimePoints,
            int larvaPoints,
            int nymphPoints,
            int adultPoints,
            int pointsPerInstar,
            int maxInstarPoints,
            float damageDealtPerPoint,
            int maxDamageDealtPoints,
            float damageTakenPerPoint,
            int maxDamageTakenPoints,
            int pointsPerEgg,
            int maxCountedEggs)
        {
            SecondsPerPoint = RequirePositive(nameof(secondsPerPoint), secondsPerPoint);
            MaxTimePoints = RequireNonNegative(nameof(maxTimePoints), maxTimePoints);
            LarvaPoints = RequireNonNegative(nameof(larvaPoints), larvaPoints);
            NymphPoints = RequireNonNegative(nameof(nymphPoints), nymphPoints);
            AdultPoints = RequireNonNegative(nameof(adultPoints), adultPoints);
            if (NymphPoints < LarvaPoints || AdultPoints < NymphPoints)
                throw new ArgumentException(
                    "A later stage must be worth at least as much as the one before it.",
                    nameof(adultPoints));

            PointsPerInstar = RequireNonNegative(nameof(pointsPerInstar), pointsPerInstar);
            MaxInstarPoints = RequireNonNegative(nameof(maxInstarPoints), maxInstarPoints);
            DamageDealtPerPoint = RequirePositive(nameof(damageDealtPerPoint), damageDealtPerPoint);
            MaxDamageDealtPoints = RequireNonNegative(nameof(maxDamageDealtPoints), maxDamageDealtPoints);
            DamageTakenPerPoint = RequirePositive(nameof(damageTakenPerPoint), damageTakenPerPoint);
            MaxDamageTakenPoints = RequireNonNegative(nameof(maxDamageTakenPoints), maxDamageTakenPoints);
            PointsPerEgg = RequireNonNegative(nameof(pointsPerEgg), pointsPerEgg);
            MaxCountedEggs = RequireNonNegative(nameof(maxCountedEggs), maxCountedEggs);
        }

        public float SecondsPerPoint { get; }
        public int MaxTimePoints { get; }
        public int LarvaPoints { get; }
        public int NymphPoints { get; }
        public int AdultPoints { get; }
        public int PointsPerInstar { get; }
        public int MaxInstarPoints { get; }
        public float DamageDealtPerPoint { get; }
        public int MaxDamageDealtPoints { get; }
        public float DamageTakenPerPoint { get; }
        public int MaxDamageTakenPoints { get; }
        public int PointsPerEgg { get; }
        public int MaxCountedEggs { get; }

        public int PointsFor(LifeStageId stage)
        {
            switch (stage)
            {
                case LifeStageId.Larva: return LarvaPoints;
                case LifeStageId.Nymph: return NymphPoints;
                case LifeStageId.Adult: return AdultPoints;
                default: return 0;
            }
        }

        public static LifeScoreConfig CreateDefault()
        {
            return new LifeScoreConfig(
                DefaultSecondsPerPoint,
                DefaultMaxTimePoints,
                DefaultLarvaPoints,
                DefaultNymphPoints,
                DefaultAdultPoints,
                DefaultPointsPerInstar,
                DefaultMaxInstarPoints,
                DefaultDamageDealtPerPoint,
                DefaultMaxDamageDealtPoints,
                DefaultDamageTakenPerPoint,
                DefaultMaxDamageTakenPoints,
                DefaultPointsPerEgg,
                DefaultMaxCountedEggs);
        }

        private static float RequireFinite(string name, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(name, "Value must be finite.");
            return value;
        }

        private static float RequirePositive(string name, float value)
        {
            value = RequireFinite(name, value);
            if (value <= 0f)
                throw new ArgumentOutOfRangeException(name, "Value must be positive.");
            return value;
        }

        private static int RequireNonNegative(string name, int value)
        {
            if (value < 0)
                throw new ArgumentOutOfRangeException(name, "Value cannot be negative.");
            return value;
        }
    }
}
