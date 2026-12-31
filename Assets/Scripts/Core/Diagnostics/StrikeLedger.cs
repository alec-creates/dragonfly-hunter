using System;
using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Remembers which strike took each prey until the catch is confirmed, so a late answer from the host counts for the
    /// strike that earned it and not for one launched since. A strike lands once, however many flies it sweeps up.
    /// A confirmation does not name its prey, but the host answers claims in the order they were made and every answer comes
    /// over one ordered channel. So once the lost prey is set aside, the oldest open claim is the one confirmed.
    /// </summary>
    public sealed class StrikeLedger
    {
        private const int NoStrike = 0;

        private readonly struct Claim
        {
            public Claim(object prey, int strike)
            {
                Prey = prey;
                Strike = strike;
            }

            public object Prey { get; }
            public int Strike { get; }
        }

        private readonly List<Claim> open = new List<Claim>();
        private int launched;
        // The strike that prey closed on now belongs to, or none before the first and once it has landed.
        private int scoring = NoStrike;

        /// <summary>A new life: catches still waiting for an answer keep their place in line but land no strike.</summary>
        public void StartLife()
        {
            scoring = NoStrike;
            for (int i = 0; i < open.Count; i++) open[i] = new Claim(open[i].Prey, NoStrike);
        }

        public void Launch() => scoring = ++launched;

        /// <summary>The hunter closed on <paramref name="prey"/>, by a strike or not. Whether it got it comes later.</summary>
        public void Close(object prey)
        {
            // Refused before and tried again: only the new claim is open.
            for (int i = open.Count - 1; i >= 0; i--)
            {
                if (ReferenceEquals(open[i].Prey, prey)) open.RemoveAt(i);
            }
            open.Add(new Claim(prey, scoring));
        }

        /// <summary>A catch was confirmed. True when it is the first one of the strike that made it.</summary>
        /// <param name="onStrike">A strike made the catch.</param>
        /// <param name="isLost">Whether a prey closed on can no longer be confirmed.</param>
        public bool Confirm(bool onStrike, Predicate<object> isLost)
        {
            for (int i = open.Count - 1; i >= 0; i--)
            {
                if (isLost(open[i].Prey)) open.RemoveAt(i);
            }
            if (open.Count == 0) return false;
            int strike = open[0].Strike;
            open.RemoveAt(0);
            if (!onStrike || strike == NoStrike) return false;

            if (scoring == strike) scoring = NoStrike;
            for (int i = 0; i < open.Count; i++)
            {
                if (open[i].Strike == strike) open[i] = new Claim(open[i].Prey, NoStrike);
            }
            return true;
        }
    }
}
