using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The one-way clock of a marsh extraction run: Dawn, a long Midday, Dusk (time to get out), then Night, which holds
    /// until the run ends instead of looping back to Dawn. The design run is 15 minutes (Dawn 0-2, Midday 2-10, Dusk 10-14,
    /// Night from 14); a shorter or longer <see cref="RunSeconds"/> scales every phase with it, so tests and play-mode
    /// checks can fast-forward a whole run. Night escalation climbs from 0 at nightfall to 1 at the end of the run (the
    /// 15th minute) and stays there. Plain C#: the day cycle feeds it the run's elapsed seconds.
    /// The marsh only plays by it while <see cref="ExtractionRunEnabled"/> is on.
    /// </summary>
    public sealed class MarshRunClock
    {
        /// <summary>
        /// Off by default: a life lasts until it is lost or completed, and the marsh's day goes round (<see cref="MarshDayLoop"/>).
        /// On, the marsh is a one-way extraction run with its countdown and relentless Night. Every machine in a session
        /// must agree on it.
        /// </summary>
        public static bool ExtractionRunEnabled { get; set; }

        // Domain reload is off in this project, so statics outlive a play session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => ExtractionRunEnabled = false;

        /// <summary>The design run length: 15 minutes.</summary>
        public const float DefaultRunSeconds = 900f;

        /// <summary>Shortest run the clock accepts, so phases never collapse to nothing.</summary>
        public const float MinRunSeconds = 15f;

        // Phase starts in fifteenths of the run, multiplied before dividing so the 15-minute run lands on exact seconds.
        private const float DesignMinutes = 15f;
        private const float MiddayMinute = 2f;
        private const float DuskMinute = 10f;
        private const float NightMinute = 14f;

        /// <summary>Lighting look (see <see cref="MarshDayCycle.Dusk"/>) at first light: the low warm sun of sunset.</summary>
        public const float DawnLook = 0.5f;

        /// <summary>Lighting look reached as Dusk ends: past sunset, the moon coming up.</summary>
        public const float DuskEndLook = 0.75f;

        // Share of the Night ramp over which the light finishes going from DuskEndLook to full night.
        private const float NightLookShare = 0.75f;

        public MarshRunClock(float runSeconds = DefaultRunSeconds)
        {
            RunSeconds = Mathf.Max(MinRunSeconds, float.IsNaN(runSeconds) ? DefaultRunSeconds : runSeconds);
        }

        /// <summary>Seconds from Dawn to full Night escalation.</summary>
        public float RunSeconds { get; }

        /// <summary>Seconds into the run that Midday starts.</summary>
        public float MiddayStart => RunSeconds * MiddayMinute / DesignMinutes;

        /// <summary>Seconds into the run that Dusk starts.</summary>
        public float DuskStart => RunSeconds * DuskMinute / DesignMinutes;

        /// <summary>Seconds into the run that Night starts.</summary>
        public float NightStart => RunSeconds * NightMinute / DesignMinutes;

        /// <summary>The phase at <paramref name="elapsed"/> seconds into the run. Night holds forever once reached.</summary>
        public RunPhase PhaseAt(double elapsed)
        {
            if (elapsed >= NightStart) return RunPhase.Night;
            if (elapsed >= DuskStart) return RunPhase.Dusk;
            if (elapsed >= MiddayStart) return RunPhase.Midday;
            return RunPhase.Dawn;
        }

        /// <summary>0 at Dawn to 1 at the end of the run; holds at 1 through the rest of Night.</summary>
        public float Progress(double elapsed) => Clamp01(elapsed / RunSeconds);

        /// <summary>0 to 1 through the phase <paramref name="elapsed"/> falls in. Night counts its escalation ramp.</summary>
        public float PhaseProgress(double elapsed)
        {
            switch (PhaseAt(elapsed))
            {
                case RunPhase.Dawn: return Clamp01(elapsed / MiddayStart);
                case RunPhase.Midday: return Clamp01((elapsed - MiddayStart) / (DuskStart - MiddayStart));
                case RunPhase.Dusk: return Clamp01((elapsed - DuskStart) / (NightStart - DuskStart));
                default: return NightIntensity(elapsed);
            }
        }

        /// <summary>Seconds left until Dusk; 0 once it has begun.</summary>
        public float SecondsUntilDusk(double elapsed) => (float)System.Math.Max(0.0, DuskStart - elapsed);

        /// <summary>Seconds left until Night; 0 once it has fallen.</summary>
        public float SecondsUntilNight(double elapsed) => (float)System.Math.Max(0.0, NightStart - elapsed);

        /// <summary>0 before Night, climbing to 1 at the end of the run, then holding at 1.</summary>
        public float NightIntensity(double elapsed) => Clamp01((elapsed - NightStart) / (RunSeconds - NightStart));

        /// <summary>
        /// The lighting look (0 full day, 0.5 sunset, 1 deepest night) at <paramref name="elapsed"/>: from the low sun of
        /// Dawn up to full day, held through Midday, down through sunset during Dusk, and into full night early in Night.
        /// </summary>
        public float LookAt(double elapsed)
        {
            switch (PhaseAt(elapsed))
            {
                case RunPhase.Dawn: return Mathf.Lerp(DawnLook, 0f, Smooth(PhaseProgress(elapsed)));
                case RunPhase.Midday: return 0f;
                case RunPhase.Dusk: return Mathf.Lerp(0f, DuskEndLook, Smooth(PhaseProgress(elapsed)));
                default: return Mathf.Lerp(DuskEndLook, 1f, Smooth(Mathf.Clamp01(NightIntensity(elapsed) / NightLookShare)));
            }
        }

        /// <summary>
        /// 0 to 1: how much thicker the fog and darker the light are than the plain night look. Starts halfway through
        /// Dusk and is full when Night escalation is, so the marsh closes in as Dusk turns to Night.
        /// </summary>
        public float Gloom(double elapsed)
        {
            double from = DuskStart + (NightStart - DuskStart) * 0.5;
            return Smooth(Clamp01((elapsed - from) / (RunSeconds - from)));
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);

        private static float Clamp01(double value) => (float)(value < 0.0 ? 0.0 : value > 1.0 ? 1.0 : value);
    }
}
