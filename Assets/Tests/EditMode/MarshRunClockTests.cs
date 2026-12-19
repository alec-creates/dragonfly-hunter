using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class MarshRunClockTests
    {
        private const double Minute = 60.0;

        [Test]
        public void TheDesignRunIsFifteenMinutesWithDuskAtTenAndNightAtFourteen()
        {
            var clock = new MarshRunClock();
            Assert.AreEqual(900f, clock.RunSeconds);
            Assert.AreEqual(120f, clock.MiddayStart, 1e-3f);
            Assert.AreEqual(600f, clock.DuskStart, 1e-3f);
            Assert.AreEqual(840f, clock.NightStart, 1e-3f);
        }

        [TestCase(0.0, RunPhase.Dawn)]
        [TestCase(119.9, RunPhase.Dawn)]
        [TestCase(120.0, RunPhase.Midday)]
        [TestCase(599.9, RunPhase.Midday)]
        [TestCase(600.0, RunPhase.Dusk)]
        [TestCase(839.9, RunPhase.Dusk)]
        [TestCase(840.0, RunPhase.Night)]
        [TestCase(900.0, RunPhase.Night)]
        public void PhasesRunDawnMiddayDuskNight(double elapsed, RunPhase expected)
        {
            Assert.AreEqual(expected, new MarshRunClock().PhaseAt(elapsed));
        }

        [Test]
        public void ThePhaseOnlyEverMovesForwardAcrossTheWholeRun()
        {
            var clock = new MarshRunClock();
            RunPhase last = clock.PhaseAt(0.0);
            for (double t = 0.0; t <= 3.0 * clock.RunSeconds; t += 0.5)
            {
                RunPhase now = clock.PhaseAt(t);
                Assert.GreaterOrEqual((int)now, (int)last, "went back at " + t);
                last = now;
            }
            Assert.AreEqual(RunPhase.Night, last);
        }

        [TestCase(900.0)]
        [TestCase(1800.0)]
        [TestCase(36000.0)]
        public void NightHoldsAndNeverLoopsBackToDawn(double elapsed)
        {
            var clock = new MarshRunClock();
            Assert.AreEqual(RunPhase.Night, clock.PhaseAt(elapsed));
            Assert.AreEqual(1f, clock.NightIntensity(elapsed));
            Assert.AreEqual(1f, clock.Progress(elapsed));
            Assert.AreEqual(1f, clock.LookAt(elapsed));
            Assert.AreEqual(1f, clock.Gloom(elapsed), 1e-5f);
        }

        [Test]
        public void CountdownsReachZeroAtTheirPhaseAndStayThere()
        {
            var clock = new MarshRunClock();
            Assert.AreEqual(600f, clock.SecondsUntilDusk(0.0), 1e-3f);
            Assert.AreEqual(840f, clock.SecondsUntilNight(0.0), 1e-3f);
            Assert.AreEqual(150f, clock.SecondsUntilDusk(7.5 * Minute), 1e-3f);
            Assert.AreEqual(390f, clock.SecondsUntilNight(7.5 * Minute), 1e-3f);
            Assert.AreEqual(0f, clock.SecondsUntilDusk(600.0));
            Assert.AreEqual(240f, clock.SecondsUntilNight(600.0), 1e-3f);
            Assert.AreEqual(0f, clock.SecondsUntilDusk(700.0));
            Assert.AreEqual(0f, clock.SecondsUntilNight(840.0));
            Assert.AreEqual(0f, clock.SecondsUntilNight(5000.0));
        }

        [Test]
        public void ProgressAndPhaseProgressAreNormalised()
        {
            var clock = new MarshRunClock();
            Assert.AreEqual(0f, clock.Progress(0.0));
            Assert.AreEqual(0.5f, clock.Progress(450.0), 1e-5f);
            Assert.AreEqual(0f, clock.Progress(-10.0));
            Assert.AreEqual(0.5f, clock.PhaseProgress(60.0), 1e-5f);
            Assert.AreEqual(0.5f, clock.PhaseProgress(360.0), 1e-5f);
            Assert.AreEqual(0.5f, clock.PhaseProgress(720.0), 1e-5f);
            Assert.AreEqual(0.5f, clock.PhaseProgress(870.0), 1e-5f);
        }

        [Test]
        public void NightEscalationClimbsThroughTheLastMinuteThenHolds()
        {
            var clock = new MarshRunClock();
            Assert.AreEqual(0f, clock.NightIntensity(0.0));
            Assert.AreEqual(0f, clock.NightIntensity(839.0));
            Assert.AreEqual(0f, clock.NightIntensity(840.0));
            Assert.AreEqual(0.5f, clock.NightIntensity(870.0), 1e-5f);
            Assert.AreEqual(1f, clock.NightIntensity(900.0));
            Assert.AreEqual(1f, clock.NightIntensity(2000.0));
        }

        [Test]
        public void TheLightRisesAtDawnHoldsAtMiddayAndDarkensThroughDuskIntoNight()
        {
            var clock = new MarshRunClock();
            Assert.AreEqual(MarshRunClock.DawnLook, clock.LookAt(0.0), 1e-5f);
            Assert.AreEqual(0f, clock.LookAt(120.0), 1e-5f);
            Assert.AreEqual(0f, clock.LookAt(450.0));
            Assert.AreEqual(0f, clock.LookAt(600.0), 1e-5f);
            Assert.AreEqual(MarshRunClock.DuskEndLook, clock.LookAt(839.999), 1e-3f);
            Assert.AreEqual(1f, clock.LookAt(900.0), 1e-5f);

            float previous = clock.LookAt(600.0);
            for (double t = 600.0; t <= 900.0; t += 1.0)
            {
                float look = clock.LookAt(t);
                Assert.GreaterOrEqual(look, previous - 1e-6f, "got lighter at " + t);
                previous = look;
            }
        }

        [Test]
        public void GloomOnlyClosesInFromLateDusk()
        {
            var clock = new MarshRunClock();
            Assert.AreEqual(0f, clock.Gloom(0.0));
            Assert.AreEqual(0f, clock.Gloom(720.0));
            Assert.That(clock.Gloom(840.0), Is.InRange(0.2f, 0.8f));
            Assert.AreEqual(1f, clock.Gloom(900.0), 1e-5f);
        }

        [Test]
        public void AShorterRunScalesEveryPhaseForFastForwardTesting()
        {
            var clock = new MarshRunClock(90f);
            Assert.AreEqual(12f, clock.MiddayStart, 1e-3f);
            Assert.AreEqual(60f, clock.DuskStart, 1e-3f);
            Assert.AreEqual(84f, clock.NightStart, 1e-3f);
            Assert.AreEqual(RunPhase.Dusk, clock.PhaseAt(70.0));
            Assert.AreEqual(RunPhase.Night, clock.PhaseAt(85.0));
            Assert.AreEqual(1f, clock.NightIntensity(90.0));
        }

        [Test]
        public void ARunTooShortOrNotANumberIsClamped()
        {
            Assert.AreEqual(MarshRunClock.MinRunSeconds, new MarshRunClock(1f).RunSeconds);
            Assert.AreEqual(MarshRunClock.DefaultRunSeconds, new MarshRunClock(float.NaN).RunSeconds);
        }
    }
}
