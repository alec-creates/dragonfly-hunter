using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class WeatherClockTests
    {
        private const float Transition = 20f;

        private static WeatherTuning Tuning(WeatherKind start)
        {
            WeatherTuning d = WeatherTuning.Default;
            return new WeatherTuning(100f, 100f, Transition, start,
                d.LookFor(WeatherKind.Calm), d.LookFor(WeatherKind.Breezy), d.LookFor(WeatherKind.LightRain),
                d.LookFor(WeatherKind.RainGusts), 1f, 1f, 1f, 1f, 100f, 9f);
        }

        private sealed class Recorder
        {
            public int Changed;
            public int Started;
            public int Finished;
            public int RainBegan;
            public int RainEnded;
            public WeatherKind StartedFrom;
            public WeatherKind StartedTo;
            public WeatherKind FinishedKind;

            public Recorder(WeatherClock clock)
            {
                clock.Changed += _ => Changed++;
                clock.TransitionStarted += (from, to) => { Started++; StartedFrom = from; StartedTo = to; };
                clock.TransitionFinished += kind => { Finished++; FinishedKind = kind; };
                clock.RainBegan += () => RainBegan++;
                clock.RainEnded += () => RainEnded++;
            }
        }

        [Test]
        public void FirstTickRaisesOnlyChanged()
        {
            var clock = new WeatherClock(4, Tuning(WeatherKind.Calm));
            var rec = new Recorder(clock);
            double midTransition = clock.Schedule.SegmentStart(3) + 1.0;

            clock.Tick(midTransition);

            Assert.AreEqual(1, rec.Changed);
            Assert.AreEqual(0, rec.Started);
            Assert.AreEqual(0, rec.Finished);
            Assert.AreEqual(0, rec.RainBegan);
            Assert.AreEqual(0, rec.RainEnded);
            Assert.AreEqual(3, clock.Current.SegmentIndex);

            var rainy = new WeatherClock(4, Tuning(WeatherKind.LightRain));
            var rainRec = new Recorder(rainy);
            rainy.Tick(10.0);
            Assert.AreEqual(0, rainRec.RainBegan, "Joining in the rain is not a rain start.");
        }

        [Test]
        public void ChangedFiresEveryTick()
        {
            var clock = new WeatherClock(4, Tuning(WeatherKind.Calm));
            var rec = new Recorder(clock);
            for (int i = 0; i < 10; i++) clock.Tick(i * 1.5);
            Assert.AreEqual(10, rec.Changed);
        }

        [Test]
        public void CrossingIntoTheNextSegmentStartsAndLaterFinishesOneTransition()
        {
            var clock = new WeatherClock(11, Tuning(WeatherKind.Calm));
            var rec = new Recorder(clock);
            WeatherSchedule schedule = clock.Schedule;
            double boundary = schedule.SegmentStart(1);

            clock.Tick(0.0);
            clock.Tick(boundary - 1.0);
            Assert.AreEqual(0, rec.Started);

            clock.Tick(boundary + 1.0);
            Assert.AreEqual(1, rec.Started);
            Assert.AreEqual(schedule.SegmentKind(0), rec.StartedFrom);
            Assert.AreEqual(schedule.SegmentKind(1), rec.StartedTo);
            Assert.AreEqual(0, rec.Finished);

            clock.Tick(boundary + 5.0);
            Assert.AreEqual(1, rec.Started, "Only once per segment.");

            clock.Tick(boundary + Transition + 1.0);
            Assert.AreEqual(1, rec.Finished);
            Assert.AreEqual(schedule.SegmentKind(1), rec.FinishedKind);

            clock.Tick(boundary + Transition + 2.0);
            Assert.AreEqual(1, rec.Finished, "Only once per segment.");
        }

        [Test]
        public void SkippingSeveralSegmentsRaisesOneStartForTheLatest()
        {
            var clock = new WeatherClock(11, Tuning(WeatherKind.Calm));
            var rec = new Recorder(clock);
            WeatherSchedule schedule = clock.Schedule;

            clock.Tick(0.0);
            clock.Tick(schedule.SegmentStart(5) + Transition + 1.0);

            Assert.AreEqual(1, rec.Started);
            Assert.AreEqual(schedule.SegmentKind(4), rec.StartedFrom);
            Assert.AreEqual(schedule.SegmentKind(5), rec.StartedTo);
            Assert.AreEqual(1, rec.Finished);
        }

        [Test]
        public void RainBeginsAndEndsOnceEachAsRainCrossesTheThresholds()
        {
            var clock = new WeatherClock(21, Tuning(WeatherKind.LightRain));
            var rec = new Recorder(clock);
            WeatherSchedule schedule = clock.Schedule;

            int dry = 1;
            while (WeatherTuning.Default.LookFor(schedule.SegmentKind(dry)).Rain > 0f) dry++;
            int wet = dry + 1;
            while (WeatherTuning.Default.LookFor(schedule.SegmentKind(wet)).Rain <= 0f) wet++;

            clock.Tick(0.0);
            double dryEnd = schedule.SegmentStart(dry) + Transition + 1.0;
            for (double t = 1.0; t <= dryEnd; t += 1.0) clock.Tick(t);
            Assert.AreEqual(0, rec.RainBegan);
            Assert.AreEqual(1, rec.RainEnded);
            Assert.Less(clock.Current.Rain, WeatherClock.RainEndedThreshold + 1e-6f);

            double wetEnd = schedule.SegmentStart(wet) + Transition + 1.0;
            for (double t = dryEnd + 1.0; t <= wetEnd; t += 1.0) clock.Tick(t);
            Assert.AreEqual(1, rec.RainBegan);
            Assert.AreEqual(1, rec.RainEnded);
        }

        [Test]
        public void FromSettingsUsesTheSettingsTuningAndSeed()
        {
            WeatherSettings settings = WeatherSettings.Load();
            Assert.IsNotNull(settings, "Falls back to defaults without an asset.");

            WeatherClock clock = WeatherClock.FromSettings(99, settings);
            Assert.AreEqual(99, clock.Seed);
            clock.Tick(0.0);
            Assert.AreEqual(settings.Tuning.StartKind, clock.Current.Kind);

            Assert.AreEqual(5, WeatherClock.FromSettings(5, null).Seed, "A missing settings object means defaults.");
        }
    }
}
