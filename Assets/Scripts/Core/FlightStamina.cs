using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The adult's flight muscles as one bar from 0 to 1. Intercepts and darts spend it; it creeps back on the wing and
    /// floods back on a perch, so a good hunter sits and picks its moment like a real percher dragonfly.
    /// </summary>
    public sealed class FlightStamina
    {
        public const float DefaultInterceptCost = 0.35f;
        public const float DefaultDartCost = 0.12f;
        public const float DefaultAirRegen = 0.06f;
        public const float DefaultPerchRegen = 0.5f;
        public const float DefaultRegenDelay = 0.8f;

        // Sums of float costs can land a hair under the price of one more intercept.
        private const float Tolerance = 1e-5f;

        private readonly float interceptCost;
        private readonly float dartCost;
        private readonly float airRegen;
        private readonly float perchRegen;
        private readonly float regenDelay;
        private float delayLeft;

        public FlightStamina(float interceptCost = DefaultInterceptCost, float dartCost = DefaultDartCost,
                             float airRegen = DefaultAirRegen, float perchRegen = DefaultPerchRegen,
                             float regenDelay = DefaultRegenDelay)
        {
            this.interceptCost = interceptCost;
            this.dartCost = dartCost;
            this.airRegen = airRegen;
            this.perchRegen = perchRegen;
            this.regenDelay = regenDelay;
        }

        public float Level { get; private set; } = 1f;
        public bool CanAffordIntercept => Level + Tolerance >= interceptCost;
        public float InterceptCost => interceptCost;

        /// <summary>How many intercepts the bar pays for as it stands.</summary>
        public int InterceptsLeft => interceptCost > 0f ? (int)((Level + Tolerance) / interceptCost) : int.MaxValue;

        /// <summary>Getting its breath back: nothing recovers until the delay after the last effort is over.</summary>
        public bool IsRecovering => Level < 1f && delayLeft <= 0f;

        /// <summary>Pays for an intercept. False, and nothing changes, when there is not enough.</summary>
        public bool TrySpendIntercept()
        {
            if (!CanAffordIntercept) return false;
            Spend(interceptCost);
            return true;
        }

        /// <summary>A dart takes what is there: it has its own charges, so tiredness never refuses one.</summary>
        public void SpendDart() => Spend(dartCost);

        /// <param name="perchRegenScale">Multiplies the perch recovery only (<see cref="InstinctId.SunWarmUp"/>).</param>
        public void Tick(float deltaTime, bool perched, float perchRegenScale = 1f)
        {
            if (!(deltaTime > 0f) || float.IsInfinity(deltaTime)) return;
            if (delayLeft > 0f)
            {
                float waited = Math.Min(delayLeft, deltaTime);
                delayLeft -= waited;
                deltaTime -= waited;
            }
            Level = Math.Min(1f, Level + (perched ? perchRegen * perchRegenScale : airRegen) * deltaTime);
        }

        /// <summary>Rested again: a new life.</summary>
        public void Refill()
        {
            Level = 1f;
            delayLeft = 0f;
        }

        private void Spend(float cost)
        {
            Level = Math.Max(0f, Level - cost);
            delayLeft = regenDelay;
        }
    }
}
