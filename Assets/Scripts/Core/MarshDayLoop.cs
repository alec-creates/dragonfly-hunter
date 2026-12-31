using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The endless day: midday, sunset, dusk, night and back to midday. The look depends only on the clock it is given, so
    /// machines that share a clock share the time of day, whenever they joined.
    /// </summary>
    public static class MarshDayLoop
    {
        /// <summary>Where in the loop <paramref name="seconds"/> falls: 0 is midday, 0.5 the middle of the night.</summary>
        public static float PhaseAt(double seconds, float cycleSeconds, float startPhase)
        {
            if (!(cycleSeconds > 0f)) return Mathf.Repeat(startPhase, 1f);
            // Wrapped as a double: a host that has been up for days would otherwise step through the day.
            double loops = seconds / cycleSeconds + startPhase;
            return Mathf.Repeat((float)(loops - Math.Floor(loops)), 1f);
        }

        /// <summary>The lighting look (0 full day, 0.5 sunset or sunrise, 1 deepest night) at <paramref name="phase"/> of the loop.</summary>
        public static float LookAt(float phase)
        {
            // Cosine loop flattened at both ends, so full day and full night each hold for a while.
            float raw = 0.5f - 0.5f * Mathf.Cos(phase * Mathf.PI * 2f);
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.88f, raw));
        }
    }
}
