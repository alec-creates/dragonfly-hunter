using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class WeatherScheduleTests
    {
        private static readonly WeatherTuning Tuning = WeatherTuning.Default;
        private const float Eps = 1e-4f;

        private static WeatherTuning FixedHold(WeatherKind start, float hold, float transition)
        {
            WeatherTuning d = Tuning;
            return new WeatherTuning(hold, hold, transition, start,
                d.LookFor(WeatherKind.Calm), d.LookFor(WeatherKind.Breezy), d.LookFor(WeatherKind.LightRain),
                d.LookFor(WeatherKind.RainGusts), 1f, 1f, 1f, 1f, hold, 9f);
        }

        private static void AssertSame(in WeatherState a, in WeatherState b)
        {
            Assert.AreEqual(a.Kind, b.Kind);
            Assert.AreEqual(a.FromKind, b.FromKind);
            Assert.AreEqual(a.SegmentIndex, b.SegmentIndex);
            Assert.AreEqual(a.Blend, b.Blend);
            Assert.AreEqual(a.WindSpeed, b.WindSpeed);
            Assert.AreEqual(a.WindDirection, b.WindDirection);
            Assert.AreEqual(a.Gust, b.Gust);
            Assert.AreEqual(a.Rain, b.Rain);
            Assert.AreEqual(a.SkyDarkness, b.SkyDarkness);
            Assert.AreEqual(a.WindSway, b.WindSway);
        }

        [Test]
        public void SameSeedAndTimeGiveIdenticalState()
        {
            var a = new WeatherSchedule(1234, Tuning);
            var b = new WeatherSchedule(1234, Tuning);
            for (double t = 0.0; t < 3600.0; t += 7.3) AssertSame(a.Sample(t), b.Sample(t));
        }

        [Test]
        public void QueryOrderDoesNotChangeResults()
        {
            var forward = new WeatherSchedule(77, Tuning);
            var jumbled = new WeatherSchedule(77, Tuning);
            const int count = 400;
            var expected = new WeatherState[count];
            for (int i = 0; i < count; i++) expected[i] = forward.Sample(i * 9.1);

            for (int i = count - 1; i >= 0; i--) AssertSame(expected[i], jumbled.Sample(i * 9.1));
            for (int i = 0; i < count; i += 3) AssertSame(expected[i], jumbled.Sample(i * 9.1));
            for (int i = count - 2; i >= 0; i -= 5) AssertSame(expected[i], jumbled.Sample(i * 9.1));
        }

        [Test]
        public void DifferentSeedsGiveDifferentSequences()
        {
            var a = new WeatherSchedule(1, Tuning);
            var b = new WeatherSchedule(2, Tuning);
            bool differs = false;
            for (int i = 0; i < 20 && !differs; i++)
            {
                differs = a.SegmentKind(i) != b.SegmentKind(i)
                    || !Mathf.Approximately((float)a.SegmentDuration(i), (float)b.SegmentDuration(i));
            }
            Assert.IsTrue(differs, "Two seeds should not share a timeline.");
            Assert.AreNotEqual(a.Sample(1500.0).Wind, b.Sample(1500.0).Wind);
        }

        [Test]
        public void RunOpensOnTheStartKindAndSettled()
        {
            var schedule = new WeatherSchedule(5, Tuning);
            WeatherState s = schedule.Sample(0.0);
            Assert.AreEqual(WeatherKind.Calm, schedule.SegmentKind(0));
            Assert.AreEqual(WeatherKind.Calm, s.Kind);
            Assert.AreEqual(0, s.SegmentIndex);
            Assert.AreEqual(1f, s.Blend);
            Assert.IsFalse(s.IsTransitioning);
            Assert.AreEqual(0f, s.Rain);
            Assert.AreEqual(Tuning.LookFor(WeatherKind.Calm).WindSpeed, s.WindSpeed);

            var rainy = new WeatherSchedule(5, FixedHold(WeatherKind.LightRain, 60f, 20f));
            Assert.AreEqual(WeatherKind.LightRain, rainy.Sample(0.0).Kind);
        }

        [Test]
        public void NegativeTimeClampsToZero()
        {
            var schedule = new WeatherSchedule(9, Tuning);
            AssertSame(schedule.Sample(0.0), schedule.Sample(-50.0));
            AssertSame(schedule.Sample(0.0), schedule.Sample(double.NaN));
        }

        [Test]
        public void KindsStepOneRungHoldsAndHeadingsStayInLimits()
        {
            for (int seed = 0; seed < 5; seed++)
            {
                var schedule = new WeatherSchedule(seed, Tuning);
                for (int i = 1; i < 300; i++)
                {
                    WeatherKind prev = schedule.SegmentKind(i - 1);
                    WeatherKind kind = schedule.SegmentKind(i);
                    Assert.AreEqual(1, Mathf.Abs((int)kind - (int)prev), $"seed {seed} segment {i}: one rung at a time");

                    double hold = schedule.SegmentDuration(i);
                    Assert.GreaterOrEqual(hold, Tuning.MinHoldSeconds - Eps);
                    Assert.LessOrEqual(hold, Tuning.MaxHoldFor(kind) + Eps);
                    if (kind == WeatherKind.RainGusts) Assert.LessOrEqual(hold, Tuning.RainGustsMaxHoldSeconds + Eps);

                    float delta = schedule.SegmentHeading(i) - schedule.SegmentHeading(i - 1);
                    while (delta > Mathf.PI) delta -= 2f * Mathf.PI;
                    while (delta < -Mathf.PI) delta += 2f * Mathf.PI;
                    Assert.LessOrEqual(Mathf.Abs(delta), WeatherSchedule.MaxHeadingDriftRadians + Eps, "wind does not flip");
                }
            }
        }

        [Test]
        public void SegmentStartsLineUpWithSegmentIndexAt()
        {
            var schedule = new WeatherSchedule(31, Tuning);
            for (int i = 0; i < 40; i++)
            {
                double start = schedule.SegmentStart(i);
                Assert.AreEqual(i, schedule.SegmentIndexAt(start));
                Assert.AreEqual(i, schedule.SegmentIndexAt(start + schedule.SegmentDuration(i) * 0.5));
                if (i > 0) Assert.AreEqual(i - 1, schedule.SegmentIndexAt(start - 0.001));
            }
        }

        [Test]
        public void TransitionIsContinuousAndBlendRunsZeroToOne()
        {
            WeatherTuning tuning = FixedHold(WeatherKind.LightRain, 60f, 20f);
            var schedule = new WeatherSchedule(42, tuning);
            double start = schedule.SegmentStart(1);
            WeatherLook from = tuning.LookFor(schedule.SegmentKind(0));
            WeatherLook to = tuning.LookFor(schedule.SegmentKind(1));
            float rainSign = Mathf.Sign(to.Rain - from.Rain);
            float darkSign = Mathf.Sign(to.SkyDarkness - from.SkyDarkness);

            WeatherState prev = schedule.Sample(start);
            Assert.AreEqual(0f, prev.Blend, Eps);
            Assert.IsTrue(prev.IsTransitioning);
            Assert.AreEqual(from.Rain, prev.Rain, Eps);

            const double dt = 0.05;
            for (double t = start + dt; t <= start + tuning.TransitionSeconds + 1e-6; t += dt)
            {
                WeatherState s = schedule.Sample(t);
                Assert.GreaterOrEqual(s.Blend, prev.Blend - Eps, "blend only rises");
                Assert.GreaterOrEqual((s.Rain - prev.Rain) * rainSign, -Eps, "rain moves one way");
                Assert.GreaterOrEqual((s.SkyDarkness - prev.SkyDarkness) * darkSign, -Eps, "sky moves one way");
                Assert.Less(Mathf.Abs(s.Rain - prev.Rain), 0.01f, "no rain jump");
                Assert.Less(Mathf.Abs(s.SkyDarkness - prev.SkyDarkness), 0.01f, "no sky jump");
                Assert.Less(Mathf.Abs(s.WindSpeed - prev.WindSpeed), 0.25f, "no wind jump");
                Assert.Less(Vector2.Dot(s.WindDirection, prev.WindDirection), 1.0001f);
                Assert.Greater(Vector2.Dot(s.WindDirection, prev.WindDirection), 0.99f, "no heading jump");
                prev = s;
            }

            WeatherState settled = schedule.Sample(start + tuning.TransitionSeconds);
            Assert.AreEqual(1f, settled.Blend);
            Assert.IsFalse(settled.IsTransitioning);
            Assert.AreEqual(0.5f, schedule.Sample(start + tuning.TransitionSeconds * 0.5).Blend, 1e-3f);
        }

        [Test]
        public void SettledValuesEqualTheKindsLook()
        {
            var schedule = new WeatherSchedule(8, Tuning);
            for (int i = 0; i < 100; i++)
            {
                double at = schedule.SegmentStart(i) + Tuning.TransitionSeconds + 0.001;
                WeatherState s = schedule.Sample(at);
                WeatherLook look = Tuning.LookFor(schedule.SegmentKind(i));
                Assert.AreEqual(i, s.SegmentIndex);
                Assert.AreEqual(1f, s.Blend);
                Assert.AreEqual(look.Rain, s.Rain);
                Assert.AreEqual(look.SkyDarkness, s.SkyDarkness);
                if (look.GustStrength == 0f)
                {
                    Assert.AreEqual(0f, s.Gust);
                    Assert.AreEqual(look.WindSpeed, s.WindSpeed);
                }
                else
                {
                    Assert.GreaterOrEqual(s.WindSpeed, look.WindSpeed - Eps);
                    Assert.LessOrEqual(s.WindSpeed, look.WindSpeed * (1f + look.GustStrength) + Eps);
                }
            }
        }

        [Test]
        public void WindIsHorizontalUnitDirectionAndSwayStaysNormalised()
        {
            var schedule = new WeatherSchedule(3, Tuning);
            for (double t = 0.0; t < 3600.0; t += 11.0)
            {
                WeatherState s = schedule.Sample(t);
                Assert.AreEqual(1f, s.WindDirection.magnitude, 1e-3f);
                Assert.AreEqual(0f, s.Wind.y);
                Assert.AreEqual(s.WindSpeed, s.Wind.magnitude, 1e-3f);
                Assert.That(s.WindSway, Is.InRange(0f, 1f));
                Assert.That(s.Gust, Is.InRange(0f, 1f));
            }
        }

        [Test]
        public void TuningClampsKeepTheScheduleSane()
        {
            WeatherTuning d = Tuning;
            var bad = new WeatherTuning(-5f, -10f, 500f, (WeatherKind)99,
                d.LookFor(WeatherKind.Calm), d.LookFor(WeatherKind.Breezy), d.LookFor(WeatherKind.LightRain),
                d.LookFor(WeatherKind.RainGusts), 0f, -1f, 0f, 0f, 0f, 0f);
            Assert.GreaterOrEqual(bad.MinHoldSeconds, 1f);
            Assert.GreaterOrEqual(bad.MaxHoldSeconds, bad.MinHoldSeconds);
            Assert.LessOrEqual(bad.TransitionSeconds, bad.MinHoldSeconds, "A blend never outlasts the shortest spell.");
            Assert.AreEqual(WeatherKind.Calm, bad.StartKind);
            Assert.Greater(bad.WeightFor(WeatherKind.Calm), 0f);
            Assert.Greater(bad.GustPeriodSeconds, 0f);
            Assert.AreEqual(1f, new WeatherSchedule(1, bad).Sample(100.0).WindDirection.magnitude, 1e-3f);
        }

        [Test]
        public void BadClockValuesAndADefaultTuningNeverStall()
        {
            var schedule = new WeatherSchedule(5, Tuning);
            WeatherState start = schedule.Sample(0.0);
            Assert.AreEqual(start.Rain, schedule.Sample(double.NaN).Rain, "NaN reads as the run start.");
            Assert.AreEqual(start.SegmentIndex, schedule.Sample(-50.0).SegmentIndex, "Negative reads as the run start.");

            WeatherState capped = schedule.Sample(WeatherSchedule.MaxTime);
            Assert.AreEqual(capped.SegmentIndex, schedule.Sample(double.PositiveInfinity).SegmentIndex);
            Assert.AreEqual(capped.SegmentIndex, schedule.Sample(1e15).SegmentIndex);

            var unclamped = new WeatherSchedule(5, default(WeatherTuning));
            Assert.Greater(unclamped.SegmentDuration(3), 0.0, "Every segment holds for some time.");
            Assert.GreaterOrEqual(unclamped.SegmentIndexAt(600.0), 1);
        }
    }
}
