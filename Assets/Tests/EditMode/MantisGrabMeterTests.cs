using DragonflyHunter.Core;
using NUnit.Framework;
using static DragonflyHunter.Tests.EditMode.MantisTestSupport;

namespace DragonflyHunter.Tests.EditMode
{
    public class MantisGrabMeterTests
    {
        [Test]
        public void ReadyReadsFull()
        {
            var meter = new MantisGrabMeter();
            meter.Observe(GrabWith(DefaultMantis));
            Assert.AreEqual(MantisGrabPhase.Ready, meter.Phase);
            Assert.AreEqual(1f, meter.Progress);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void TheWindUpFillsFromEmptyToFullWhateverItsLength(bool ambush)
        {
            MantisGrab grab = GrabWith(DefaultMantis);
            var meter = new MantisGrabMeter();
            Assert.IsTrue(grab.TryBegin(ambush));
            meter.Observe(grab);
            Assert.AreEqual(MantisGrabPhase.WindUp, meter.Phase);
            Assert.AreEqual(0f, meter.Progress, 1e-5f);

            float previous = 0f;
            int guard = 0;
            while (grab.Phase == MantisGrabPhase.WindUp && guard++ < 100)
            {
                grab.Tick(0.02f);
                meter.Observe(grab);
                Assert.GreaterOrEqual(meter.Progress, previous);
                previous = meter.Progress;
            }
            Assert.AreEqual(1f, meter.Progress, 1e-5f);
        }

        [Test]
        public void TheHoldAndTheRecoveryEachRunZeroToOne()
        {
            MantisGrab grab = Holding(DefaultMantis);
            var meter = new MantisGrabMeter();
            meter.Observe(grab);
            Assert.AreEqual(MantisGrabPhase.Holding, meter.Phase);
            Assert.AreEqual(0f, meter.Progress, 1e-5f);
            grab.Tick(grab.HoldSeconds * 0.5f);
            meter.Observe(grab);
            Assert.AreEqual(0.5f, meter.Progress, 1e-3f);

            grab.Tick(grab.HoldSeconds);
            meter.Observe(grab);
            Assert.AreEqual(MantisGrabPhase.Recovering, meter.Phase);
            Assert.AreEqual(0f, meter.Progress, 1e-5f, "The cooldown ring starts empty.");
            grab.Tick(Tuning.Grab.ReleaseRecoverySeconds * 0.25f);
            meter.Observe(grab);
            Assert.AreEqual(0.25f, meter.Progress, 1e-3f);
        }

        [Test]
        public void ASlowMissRecoveryStillFillsTheRingOnce()
        {
            MantisGrab grab = GrabWith(Build(SpeciesId.PrayingMantis, Raptorial));
            var meter = new MantisGrabMeter();
            WindUp(grab);
            grab.ResolveNoTarget();
            meter.Observe(grab);
            Assert.AreEqual(MantisGrabPhase.Recovering, meter.Phase);
            float half = grab.RecoveryRemaining * 0.5f;
            grab.Tick(half);
            meter.Observe(grab);
            Assert.AreEqual(0.5f, meter.Progress, 1e-3f);
        }

        [Test]
        public void ResetAndANullGrabAreSafe()
        {
            var meter = new MantisGrabMeter();
            meter.Observe(null);
            Assert.AreEqual(1f, meter.Progress);
            MantisGrab grab = GrabWith(DefaultMantis);
            grab.TryBegin(false);
            meter.Observe(grab);
            meter.Reset();
            Assert.AreEqual(MantisGrabPhase.Ready, meter.Phase);
            Assert.AreEqual(1f, meter.Progress);
        }
    }
}
