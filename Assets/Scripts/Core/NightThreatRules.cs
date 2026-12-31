using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// How hard the marsh's birds hunt. Normally the light decides (<see cref="LevelInLight"/>): a mild rise from sunset into
    /// night that is gone again by sunrise. In an extraction run the run's clock decides (<see cref="Level"/>): Dawn and
    /// Midday are the normal marsh. Dusk jumps the pressure up at once and keeps climbing, so players who head for the exit then are
    /// rewarded; Night is relentless and only gets worse, so staying out greedy is usually fatal. Every curve reads one
    /// threat level from 0 (day) to 1 (deep Night), and each returns exactly the day value at 0, so daylight and
    /// the Arena play as before.
    /// </summary>
    public static class NightThreatRules
    {
        /// <summary>Threat level the moment Dusk begins: the sharp step up from day.</summary>
        public const float DuskStartLevel = 0.25f;

        /// <summary>Threat level as Dusk ends.</summary>
        public const float DuskEndLevel = 0.5f;

        /// <summary>Threat level the moment Night falls.</summary>
        public const float NightStartLevel = 0.7f;

        /// <summary>
        /// The most a night of the looping day reaches: as hard as late Dusk in a run. A bird makes one more dive and visits
        /// sooner, but no extra birds come and its dives can still be dodged.
        /// </summary>
        public const float LoopNightLevel = DuskEndLevel;

        /// <summary>Lighting look (<see cref="MarshDayCycle.Dusk"/>) at sunset and sunrise: birds are calm in anything lighter.</summary>
        private const float SunsetLook = 0.5f;

        /// <summary>The threat level of the looping day in a light of <paramref name="dusk01"/> (0 full day, 1 deepest night).</summary>
        public static float LevelInLight(float dusk01) =>
            LoopNightLevel * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(SunsetLook, 1f, Clamp(dusk01)));

        /// <summary>The threat level at <paramref name="elapsed"/> seconds into a run on <paramref name="clock"/>.</summary>
        public static float Level(MarshRunClock clock, double elapsed)
        {
            if (clock == null) return 0f;
            switch (clock.PhaseAt(elapsed))
            {
                case RunPhase.Dusk: return Mathf.Lerp(DuskStartLevel, DuskEndLevel, clock.PhaseProgress(elapsed));
                case RunPhase.Night: return Mathf.Lerp(NightStartLevel, 1f, clock.NightIntensity(elapsed));
                default: return 0f;
            }
        }

        /// <summary>Multiplier on the wait between bird visits: 1 by day, about an eighth in deep Night.</summary>
        public static float VisitIntervalScale(float level) => Mathf.Lerp(1f, 0.12f, Clamp(level));

        /// <summary>Birds allowed in the marsh on top of the usual cap: none by day or at Dusk, 1 at nightfall, 2 in deep Night.</summary>
        public static int ExtraBirds(float level) => Mathf.Clamp(Mathf.FloorToInt(Clamp(level) * 3f - 0.9f), 0, 2);

        /// <summary>Extra dives a bird makes before leaving: 1 from late Dusk, 2 in deep Night.</summary>
        public static int ExtraDives(float level) => Mathf.Clamp(Mathf.FloorToInt(Clamp(level) * 2.5f), 0, 2);

        /// <summary>Multiplier on how far a bird spots its prey: up to 1.6x.</summary>
        public static float DetectRangeScale(float level) => 1f + 0.6f * Clamp(level);

        /// <summary>Multiplier on dive speed: up to 1.45x.</summary>
        public static float DiveSpeedScale(float level) => 1f + 0.45f * Clamp(level);

        /// <summary>
        /// Multiplier on how sharply a dive corrects (tracking aggression). Rises with the square of the level, so Dusk
        /// birds are still dodgeable (about 1.1x to 1.4x) and Night birds track nearly every dart (up to 2.6x).
        /// </summary>
        public static float TurnRateScale(float level)
        {
            float t = Clamp(level);
            return 1f + 1.6f * t * t;
        }

        /// <summary>Multiplier on how long a bird circles before committing: down to a quarter.</summary>
        public static float HoverScale(float level) => Mathf.Lerp(1f, 0.25f, Clamp(level));

        /// <summary>Multiplier on the shadow-and-call warning before a dive: down to 0.55x, never gone.</summary>
        public static float WarningSecondsScale(float level) => Mathf.Lerp(1f, 0.55f, Clamp(level));

        /// <summary>Multiplier on how long birds leave a player alone after a dive: down to a tenth.</summary>
        public static float CooldownScale(float level) => Mathf.Lerp(1f, 0.1f, Clamp(level));

        /// <summary>Multiplier on how long a bird keeps circling for prey it cannot see before leaving: up to 4x.</summary>
        public static float PatienceScale(float level) => Mathf.Lerp(1f, 4f, Clamp(level));

        /// <summary>Chance a due visit goes ahead when only moths are out: from the day rate up to always.</summary>
        public static float MothOnlyVisitRate(float dayRate, float level) => Mathf.Lerp(Mathf.Clamp01(dayRate), 1f, Clamp(level));

        /// <summary>How loud the warning cue is, 0 to 1: the threat level itself.</summary>
        public static float WarningIntensity(float level) => Clamp(level);

        private static float Clamp(float level) => float.IsNaN(level) ? 0f : Mathf.Clamp01(level);
    }
}
