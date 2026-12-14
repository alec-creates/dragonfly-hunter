using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Vitality, bite, and body size for one life stage. A forager stage may deal no damage.
    /// <see cref="SpeciesCombatTuning"/> rejects a hunter that cannot actually bite.
    /// </summary>
    public sealed class StageCombatTuning
    {
        public StageCombatTuning(
            LifeStageId stage,
            float maxVitality,
            float attackDamage,
            float strikeCooldown,
            float strikeRange,
            float sizePower)
        {
            if (!Enum.IsDefined(typeof(LifeStageId), stage))
                throw new ArgumentOutOfRangeException(nameof(stage), "Unknown life stage.");

            Stage = stage;
            MaxVitality = RequirePositive(nameof(maxVitality), maxVitality);
            AttackDamage = RequireNonNegative(nameof(attackDamage), attackDamage);
            StrikeCooldown = RequireNonNegative(nameof(strikeCooldown), strikeCooldown);
            StrikeRange = RequireNonNegative(nameof(strikeRange), strikeRange);
            SizePower = RequirePositive(nameof(sizePower), sizePower);

            if (AttackDamage > 0f && (StrikeCooldown <= 0f || StrikeRange <= 0f))
                throw new ArgumentException(
                    "A stage that deals damage needs a strike range and a cooldown.",
                    nameof(attackDamage));
        }

        public LifeStageId Stage { get; }
        public float MaxVitality { get; }
        public float AttackDamage { get; }
        public float StrikeCooldown { get; }
        public float StrikeRange { get; }
        /// <summary>Body size before instar. Larger is harder to slip away from and hits harder.</summary>
        public float SizePower { get; }

        private static float RequireFinite(string name, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(name, "Value must be finite.");
            return value;
        }

        private static float RequireNonNegative(string name, float value)
        {
            value = RequireFinite(name, value);
            if (value < 0f)
                throw new ArgumentOutOfRangeException(name, "Value cannot be negative.");
            return value;
        }

        private static float RequirePositive(string name, float value)
        {
            value = RequireFinite(name, value);
            if (value <= 0f)
                throw new ArgumentOutOfRangeException(name, "Value must be positive.");
            return value;
        }
    }
}
