using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class StillnessTrackerTests
    {
        [Test]
        public void FillsWhileStillAndIsReadyAfterTheFillTime()
        {
            var still = new StillnessTracker();
            still.Tick(1f, 0f);
            Assert.AreEqual(0.5f, still.Charge, 1e-5f);
            Assert.IsTrue(still.IsStill);
            Assert.IsFalse(still.IsReady);
            still.Tick(1.5f, 0f);
            Assert.AreEqual(1f, still.Charge);
            Assert.IsTrue(still.IsReady);
        }

        [Test]
        public void DrainsTwiceAsFastAsItFillsWhenMoving()
        {
            var still = new StillnessTracker();
            still.Tick(3f, 0f);
            still.Tick(0.5f, 3f);
            Assert.AreEqual(0.5f, still.Charge, 1e-5f);
            Assert.IsFalse(still.IsStill);
            still.Tick(5f, 3f);
            Assert.AreEqual(0f, still.Charge);
        }

        [Test]
        public void TheStillSpeedIsInclusiveAndNaNCountsAsMoving()
        {
            var still = new StillnessTracker();
            still.Tick(0.1f, StillnessTuning.DefaultStillSpeed);
            Assert.IsTrue(still.IsStill);
            still.Tick(0.1f, StillnessTuning.DefaultStillSpeed + 0.01f);
            Assert.IsFalse(still.IsStill);
            still.Tick(0.1f, float.NaN);
            Assert.IsFalse(still.IsStill);
        }

        [Test]
        public void BreakingCoverEmptiesTheChargeAtOnce()
        {
            var still = new StillnessTracker();
            still.Tick(3f, 0f);
            still.Tick(0.01f, 0f, breakCover: true);
            Assert.AreEqual(0f, still.Charge);
            Assert.IsFalse(still.IsStill);

            still.Tick(3f, 0f);
            still.Break();
            Assert.AreEqual(0f, still.Charge);
            Assert.IsFalse(still.IsReady);
        }

        [Test]
        public void BadDeltasChangeNothing()
        {
            var still = new StillnessTracker();
            still.Tick(1f, 0f);
            still.Tick(float.NaN, 5f);
            still.Tick(-1f, 5f);
            still.Tick(0f, 5f);
            still.Tick(float.PositiveInfinity, 5f);
            Assert.AreEqual(0.5f, still.Charge, 1e-5f);
        }

        [Test]
        public void EveryAmbushSourceSharesOneThreshold()
        {
            Assert.AreEqual(StillnessTuning.DefaultStillSpeed, MantisRules.StillSpeed);
            Assert.AreEqual(StillnessTuning.DefaultStillSpeed, PartConditions.StillSpeed);
            Assert.AreEqual(StillnessTuning.DefaultStillSpeed, MantisCamouflageTuning.Default.StillSpeed);
            Assert.AreEqual(StillnessTuning.DefaultSecondsToFill, MantisCamouflageTuning.Default.SecondsToFill);
            Assert.AreEqual(StillnessTuning.DefaultSecondsToBreak, MantisCamouflageTuning.Default.SecondsToBreak);

            float atThreshold = StillnessTuning.DefaultStillSpeed;
            Assert.IsTrue((PartConditions.FromMotion(atThreshold, false, false) & PartCondition.Still) != 0);
            Assert.IsFalse((PartConditions.FromMotion(atThreshold + 0.05f, false, false) & PartCondition.Still) != 0);
        }

        [Test]
        public void TheNpcMantisTrackerAndThePlayerCamouflageChargeInStep()
        {
            var npc = new MantisAmbushTracker();
            var player = new MantisCamouflage(MantisCamouflageTuning.Default, null);
            // Still, creeping (1 m/s, which drains slowly for both) and walking.
            float[] speeds = { 0f, 0f, 0.2f, 1f, 0f, 0f, 0f, 3f, 0f };
            bool moved = false;
            foreach (float speed in speeds)
            {
                // A player waits out the refill delay after moving; from then on both charge alike.
                bool still = speed <= MantisRules.StillSpeed;
                if (moved && still) player.Tick(MantisCamouflageTuning.Default.RefillDelay, speed, false, false);
                moved = !still;
                npc.Tick(0.7f, speed);
                player.Tick(0.7f, speed, false, false);
                Assert.AreEqual(player.Level, npc.AmbushCharge, 1e-5f, "speed " + speed);
                Assert.AreEqual(player.IsFullyCamouflaged, npc.IsAmbushReady);
            }

            Assert.AreSame(npc.Stillness, npc.Stillness);
            Assert.AreEqual(npc.AmbushCharge, npc.Stillness.Charge);
        }

        [Test]
        public void ACreepingNpcMantisKeepsCoverButMustStopToLunge()
        {
            var npc = new MantisAmbushTracker();
            npc.Tick(3f, 0f);
            // The starving hunt creep: 1.25 m/s patrol speed x 1.6 chase x 0.2 urgency.
            npc.Tick(1f, 0.4f);
            Assert.AreEqual(0.8f, npc.AmbushCharge, 1e-4f);
            Assert.GreaterOrEqual(npc.AmbushCharge, PerchAlarm.HiddenCamouflage, "The perch alarm still feels it coming.");
            Assert.IsFalse(npc.IsLungeReady);
            npc.Tick(0.5f, 0f);
            Assert.IsTrue(npc.IsLungeReady);
        }

        [Test]
        public void ALungeBreaksTheNpcMantisStillness()
        {
            var npc = new MantisAmbushTracker();
            npc.Tick(3f, 0f);
            Assert.IsTrue(npc.IsLungeReady);
            Assert.IsTrue(npc.TryLunge(1f));
            Assert.AreEqual(0f, npc.Stillness.Charge);
            Assert.IsFalse(npc.IsAmbushReady);
        }

        [Test]
        public void PartStillFlagFollowsATrackerThatBrokeCover()
        {
            var still = new StillnessTracker();
            still.Tick(0.5f, 0f);
            Assert.IsTrue((PartConditions.FromMotion(still, 0f, false, false) & PartCondition.Still) != 0);

            still.Tick(0.1f, 0f, breakCover: true);
            PartCondition broken = PartConditions.FromMotion(still, 0f, false, false);
            Assert.IsFalse((broken & PartCondition.Still) != 0);
            Assert.IsTrue((broken & PartCondition.Slow) != 0);
        }
    }
}
