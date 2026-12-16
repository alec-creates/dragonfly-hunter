using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The seeded weather timeline. The host shares only a seed and a clock; every machine builds the same schedule and gets
    /// the same weather at the same time. Spells ("segments") are rolled from a stateless hash of (seed, index), so results
    /// never depend on the order of queries. The last segment found is cached so a clock that only moves forward walks a
    /// step or two per call; asking for an earlier time restarts from segment 0. Times are seconds since the run started.
    /// Not thread safe, and <see cref="Sample"/> does not allocate.
    /// </summary>
    public sealed class WeatherSchedule
    {
        /// <summary>The wind heading turns by at most this much (60 degrees) from one spell to the next.</summary>
        public const float MaxHeadingDriftRadians = 1.0471976f;

        private const int SaltKind = 1;
        private const int SaltHold = 2;
        private const int SaltHeading = 3;
        private const int SaltGustPhase = 10;
        private const int SaltGustPeriod = 20;
        private const float TwoPi = 6.2831855f;

        /// <summary>
        /// Latest time the schedule walks to (about 115 days). A bad or hostile clock value past it reads as this time,
        /// so it can never stall every client walking segments.
        /// </summary>
        public const double MaxTime = 1e7;

        // Shortest hold, even for a default (unclamped) tuning, so walking forward always makes progress.
        private const double MinHold = 1.0;

        private readonly int seed;
        private readonly WeatherTuning tuning;
        private readonly float windReference;
        private readonly float gustPeriod0;
        private readonly float gustPeriod1;
        private readonly float gustPeriod2;
        private readonly float gustPhase0;
        private readonly float gustPhase1;
        private readonly float gustPhase2;

        private int segIndex;
        private double segStart;
        private double segHold;
        private WeatherKind segKind;
        private WeatherKind prevKind;
        private float segHeading;
        private float prevHeading;

        public WeatherSchedule(int seed, WeatherTuning tuning)
        {
            this.seed = seed;
            this.tuning = tuning;

            float reference = 0.01f;
            for (int i = 0; i <= (int)WeatherKind.RainGusts; i++)
            {
                WeatherLook look = tuning.LookFor((WeatherKind)i);
                float peak = look.WindSpeed * (1f + look.GustStrength);
                if (peak > reference) reference = peak;
            }
            windReference = reference;

            // Three sines at unrelated periods read as irregular gusts without ever repeating a visible rhythm.
            float baseScale = 0.85f + 0.3f * WeatherHash.Unit(seed, 0, SaltGustPeriod);
            gustPeriod0 = tuning.GustPeriodSeconds * baseScale;
            gustPeriod1 = gustPeriod0 * 0.53f;
            gustPeriod2 = gustPeriod0 * 0.31f;
            gustPhase0 = WeatherHash.Unit(seed, 0, SaltGustPhase);
            gustPhase1 = WeatherHash.Unit(seed, 1, SaltGustPhase);
            gustPhase2 = WeatherHash.Unit(seed, 2, SaltGustPhase);

            Restart();
        }

        public int Seed => seed;
        public WeatherTuning Tuning => tuning;

        /// <summary>Index of the segment that is running at <paramref name="time"/>.</summary>
        public int SegmentIndexAt(double time)
        {
            SeekTime(time);
            return segIndex;
        }

        public double SegmentStart(int index)
        {
            SeekIndex(index);
            return segStart;
        }

        public double SegmentDuration(int index)
        {
            SeekIndex(index);
            return segHold;
        }

        public WeatherKind SegmentKind(int index)
        {
            SeekIndex(index);
            return segKind;
        }

        /// <summary>Wind heading of a segment in radians, in [-pi, pi]; 0 points along world +X, pi/2 along +Z.</summary>
        public float SegmentHeading(int index)
        {
            SeekIndex(index);
            return segHeading;
        }

        public WeatherState Sample(double time)
        {
            time = ClampTime(time);
            SeekTime(time);
            double elapsed = time - segStart;

            float blend = 1f;
            if (segIndex > 0 && elapsed < tuning.TransitionSeconds)
            {
                float t = (float)(elapsed / tuning.TransitionSeconds);
                blend = t * t * (3f - 2f * t);
            }

            WeatherLook look = WeatherLook.Lerp(tuning.LookFor(prevKind), tuning.LookFor(segKind), blend);

            float heading = segHeading;
            if (blend < 1f) heading = prevHeading + WrapAngle(segHeading - prevHeading) * blend;

            float gust = GustNoise(time) * look.GustStrength;
            float windSpeed = look.WindSpeed * (1f + gust);
            var direction = new Vector2(Mathf.Cos(heading), Mathf.Sin(heading));

            return new WeatherState(segKind, prevKind, blend, windSpeed, direction, gust, look.Rain, look.SkyDarkness,
                Mathf.Clamp01(windSpeed / windReference), segIndex);
        }

        private void Restart()
        {
            segIndex = 0;
            segStart = 0.0;
            segKind = tuning.StartKind;
            prevKind = segKind;
            segHeading = WrapAngle(WeatherHash.Unit(seed, 0, SaltHeading) * TwoPi);
            prevHeading = segHeading;
            segHold = HoldFor(0, segKind);
        }

        private void SeekTime(double time)
        {
            time = ClampTime(time);
            if (time < segStart) Restart();
            while (time >= segStart + segHold) Advance();
        }

        private void SeekIndex(int index)
        {
            if (index < 0) index = 0;
            if (index < segIndex) Restart();
            while (segIndex < index) Advance();
        }

        private void Advance()
        {
            segStart += segHold;
            segIndex++;
            prevKind = segKind;
            prevHeading = segHeading;
            segKind = NextKind(prevKind, segIndex);
            // Small turns only, so the wind drifts round the compass instead of flipping.
            float turn = (WeatherHash.Unit(seed, segIndex, SaltHeading) * 2f - 1f) * MaxHeadingDriftRadians;
            segHeading = WrapAngle(prevHeading + turn);
            segHold = HoldFor(segIndex, segKind);
        }

        private double HoldFor(int index, WeatherKind kind)
        {
            float min = tuning.MinHoldSeconds;
            float max = tuning.MaxHoldFor(kind);
            double hold = min + (max - min) * WeatherHash.Unit(seed, index, SaltHold);
            return hold > MinHold ? hold : MinHold;
        }

        // NaN and negatives read as the start of the run.
        private static double ClampTime(double time) => !(time > 0.0) ? 0.0 : time < MaxTime ? time : MaxTime;

        private WeatherKind NextKind(WeatherKind current, int index)
        {
            if (current == WeatherKind.Calm) return WeatherKind.Breezy;
            if (current == WeatherKind.RainGusts) return WeatherKind.LightRain;

            WeatherKind down = current - 1;
            WeatherKind up = current + 1;
            float downWeight = tuning.WeightFor(down);
            float total = downWeight + tuning.WeightFor(up);
            return WeatherHash.Unit(seed, index, SaltKind) * total < downWeight ? down : up;
        }

        private float GustNoise(double time)
        {
            float a = Mathf.Sin(Phase(time, gustPeriod0, gustPhase0));
            float b = Mathf.Sin(Phase(time, gustPeriod1, gustPhase1));
            float c = Mathf.Sin(Phase(time, gustPeriod2, gustPhase2));
            return 0.5f + 0.5f * (0.5f * a + 0.3f * b + 0.2f * c);
        }

        // Phase is reduced in double so long runs keep float precision in the sine argument.
        private static float Phase(double time, float period, float offset)
        {
            double cycles = time / period + offset;
            cycles -= (long)cycles;
            return (float)(cycles * TwoPi);
        }

        private static float WrapAngle(float angle)
        {
            while (angle > Mathf.PI) angle -= TwoPi;
            while (angle < -Mathf.PI) angle += TwoPi;
            return angle;
        }
    }
}
