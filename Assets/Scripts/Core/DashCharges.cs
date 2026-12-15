using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Dash charges that come back one at a time: the dragonfly's Double Dash (two charges) and the moth's single dash,
    /// and any other ability on a cooldown (one charge). Spending a charge never resets the one already recharging, so a
    /// dash in and a dash out leave the first charge halfway back. Plain C#: the owner keeps one to predict and draw the
    /// pips, and the host keeps its own to decide. <see cref="TryUse"/>'s grace lets the host accept a charge its clock
    /// has not quite finished, so network jitter does not refuse a dash the owner saw as ready.
    /// </summary>
    public sealed class DashCharges
    {
        private int maxCharges;
        private float rechargeSeconds;
        private float recharged;

        public DashCharges(int maxCharges, float rechargeSeconds)
        {
            Configure(maxCharges, rechargeSeconds);
            Charges = this.maxCharges;
        }

        public int MaxCharges => maxCharges;
        public int Charges { get; private set; }
        /// <summary>Seconds for one charge to come back.</summary>
        public float RechargeSeconds => rechargeSeconds;
        public bool IsFull => Charges >= maxCharges;
        public bool CanUse => Charges > 0;

        /// <summary>0 to 1 toward the next charge. 0 while full.</summary>
        public float Progress => IsFull || rechargeSeconds <= 0f ? 0f : Clamp01(recharged / rechargeSeconds);

        /// <summary>Seconds until the next charge is back. 0 while full.</summary>
        public float SecondsToNext => IsFull ? 0f : Math.Max(0f, rechargeSeconds - recharged);

        /// <summary>
        /// Changes the tuning in place (an Inspector edit, a part that slows the recharge). Charges above the new
        /// maximum are dropped; the charge in progress keeps its share of the way back.
        /// </summary>
        public void Configure(int maxCharges, float rechargeSeconds)
        {
            if (maxCharges < 1) throw new ArgumentOutOfRangeException(nameof(maxCharges), "A dash needs at least one charge.");
            if (float.IsNaN(rechargeSeconds) || float.IsInfinity(rechargeSeconds) || rechargeSeconds < 0f)
                throw new ArgumentOutOfRangeException(nameof(rechargeSeconds), "Recharge must be a finite, non-negative time.");

            float share = this.rechargeSeconds > 0f ? recharged / this.rechargeSeconds : 0f;
            this.maxCharges = maxCharges;
            this.rechargeSeconds = rechargeSeconds;
            recharged = Clamp01(share) * rechargeSeconds;
            if (Charges > maxCharges) Charges = maxCharges;
            if (IsFull) recharged = 0f;
        }

        /// <summary>Advances the recharge. One charge at a time; leftover time carries into the next.</summary>
        public void Tick(float deltaTime)
        {
            if (IsFull || !(deltaTime > 0f) || float.IsInfinity(deltaTime)) return;
            if (rechargeSeconds <= 0f)
            {
                Charges = maxCharges;
                recharged = 0f;
                return;
            }

            recharged += deltaTime;
            while (recharged >= rechargeSeconds && !IsFull)
            {
                recharged -= rechargeSeconds;
                Charges++;
            }
            if (IsFull) recharged = 0f;
        }

        /// <summary>
        /// Spends a charge. With none left, a charge within <paramref name="graceSeconds"/> of coming back is spent
        /// instead (its progress starts over). False, and nothing changes, otherwise.
        /// </summary>
        public bool TryUse(float graceSeconds = 0f)
        {
            if (Charges > 0)
            {
                Charges--;
                return true;
            }

            if (graceSeconds > 0f && SecondsToNext <= graceSeconds)
            {
                recharged = 0f;
                return true;
            }
            return false;
        }

        /// <summary>Every charge back, nothing recharging: a new life or round.</summary>
        public void Refill()
        {
            Charges = maxCharges;
            recharged = 0f;
        }

        /// <summary>Adopts another copy's state (the host's, after it refused a dash). Out-of-range values clamp.</summary>
        public void SetState(int charges, float progress)
        {
            Charges = charges < 0 ? 0 : charges > maxCharges ? maxCharges : charges;
            recharged = IsFull || float.IsNaN(progress) ? 0f : Clamp01(progress) * rechargeSeconds;
        }

        private static float Clamp01(float value) => value < 0f ? 0f : value > 1f ? 1f : value;
    }
}
