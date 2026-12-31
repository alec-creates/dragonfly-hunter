using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class MarshDayLoopTests
    {
        private const float Cycle = 540f;

        private bool extraction;

        [SetUp]
        public void RememberTheToggle() => extraction = MarshRunClock.ExtractionRunEnabled;

        [TearDown]
        public void RestoreTheToggle() => MarshRunClock.ExtractionRunEnabled = extraction;

        private static float LookAt(double seconds) => MarshDayLoop.LookAt(MarshDayLoop.PhaseAt(seconds, Cycle, 0f));

        [Test]
        public void ExtractionRunsAreOffUnlessTurnedOn()
        {
            Assert.IsFalse(MarshRunClock.ExtractionRunEnabled);
            MarshRunClock.ExtractionRunEnabled = true;
            Assert.IsTrue(MarshRunClock.ExtractionRunEnabled);
        }

        [Test, Category("Smoke")]
        public void TheDayGoesRoundThroughSunsetNightAndSunrise()
        {
            Assert.AreEqual(0f, LookAt(0.0), 1e-4f);
            Assert.AreEqual(0.5f, LookAt(Cycle * 0.25), 1e-3f);
            Assert.AreEqual(1f, LookAt(Cycle * 0.5), 1e-4f);
            Assert.AreEqual(0.5f, LookAt(Cycle * 0.75), 1e-3f);
            Assert.AreEqual(0f, LookAt(Cycle), 1e-4f);
        }

        [Test]
        public void EveryDayIsTheSameHoweverLongTheHostHasBeenUp()
        {
            for (double t = 0.0; t < Cycle; t += 15.0)
            {
                Assert.AreEqual(LookAt(t), LookAt(t + Cycle), 1e-3f, "the second day at " + t);
                Assert.AreEqual(LookAt(t), LookAt(t + Cycle * 5000.0), 1e-3f, "a month in at " + t);
            }
        }

        [Test]
        public void TheStartPhaseAndABrokenCycleAreSafe()
        {
            Assert.AreEqual(0.05f, MarshDayLoop.PhaseAt(0.0, Cycle, 0.05f), 1e-5f);
            Assert.AreEqual(0.3f, MarshDayLoop.PhaseAt(100.0, 0f, 0.3f), 1e-5f);
            Assert.That(MarshDayLoop.PhaseAt(-30.0, Cycle, 0f), Is.InRange(0f, 1f));
        }
    }
}
