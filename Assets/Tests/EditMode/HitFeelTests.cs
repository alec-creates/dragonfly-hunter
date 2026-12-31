using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    /// <summary>The feel of speed, size and impact: dive kick, growth framing and hit-stop.</summary>
    public class HitFeelTests
    {
        [Test]
        public void ADiveOpensTheViewWithItsDescentAndLevelFlightDoesNot()
        {
            const float full = ChaseFovKick.DefaultDiveDegrees;
            Assert.AreEqual(0f, ChaseFovKick.Dive(0f, full), "Level.");
            Assert.AreEqual(0f, ChaseFovKick.Dive(12f, full), "Climbing.");
            Assert.AreEqual(0f, ChaseFovKick.Dive(-ChaseFovKick.DiveStartSpeed, full), 1e-5f, "A gentle descent.");
            Assert.AreEqual(3.5f, ChaseFovKick.Dive(-7f, full), 1e-4f, "Half way from 5 to 9 m/s.");
            Assert.AreEqual(full, ChaseFovKick.Dive(-30f, full), 1e-5f, "Never past the full kick.");
            Assert.AreEqual(ChaseFovKick.MaxDegrees, ChaseFovKick.Dive(-30f, 90f), 1e-5f, "Kicks are capped.");
            Assert.AreEqual(0f, ChaseFovKick.Dive(float.NaN, full), "Broken input adds nothing.");
        }

        [Test]
        public void AGrownBugWidensTheRestingViewALittle()
        {
            Assert.AreEqual(0f, CreatureFraming.FovOffset(1f), 1e-5f, "The species model keeps the player's setting.");
            float apex = CreatureFraming.FovOffset(CreatureFraming.Scale(GrowthLifecycle.ModelScale(GrowthStage.ApexElder), 1f));
            Assert.That(apex, Is.InRange(2f, 3f));
            Assert.Less(CreatureFraming.FovOffset(0.9f), 0f);
            Assert.AreEqual(CreatureFraming.MaxFovOffset, CreatureFraming.FovOffset(CreatureFraming.MaxScale), 1e-5f);
            Assert.AreEqual(-CreatureFraming.MaxFovOffset, CreatureFraming.FovOffset(CreatureFraming.MinScale), 1e-5f);
            Assert.AreEqual(0f, CreatureFraming.FovOffset(float.NaN));
        }

        [Test]
        public void HitStopsStayInsideTheFortyToSixtyMillisecondBand()
        {
            Assert.AreEqual(0.045f, HitStopRules.Seconds(0.045f), 1e-6f);
            Assert.AreEqual(HitStopRules.MaxSeconds, HitStopRules.Seconds(0.2f));
            Assert.AreEqual(HitStopRules.MinSeconds, HitStopRules.Seconds(0.01f));
            Assert.AreEqual(0f, HitStopRules.Seconds(0f), "0 switches it off.");
            Assert.That(HitStopRules.CatchSeconds, Is.InRange(HitStopRules.MinSeconds, HitStopRules.MaxSeconds));
            Assert.That(HitStopRules.InterceptCatchSeconds, Is.InRange(HitStopRules.CatchSeconds, HitStopRules.MaxSeconds));
        }

        [Test]
        public void AHitStopNeverTakesTheClockFromAPause()
        {
            const float slowed = 0.05f;
            Assert.IsTrue(HitStopRules.MaySlowTime(1f, false, slowed), "Normal time: a fresh freeze may start.");
            Assert.IsFalse(HitStopRules.MaySlowTime(0f, false, slowed), "Paused before it.");
            Assert.IsFalse(HitStopRules.MaySlowTime(slowed, false, slowed), "Slowed by something else.");
            Assert.IsTrue(HitStopRules.MaySlowTime(slowed, true, slowed), "A second hit runs its own freeze on.");
            Assert.IsFalse(HitStopRules.MaySlowTime(0f, true, slowed), "Paused mid-freeze: a second hit must not unpause.");
        }

        [Test, Category("Smoke")]
        public void ASessionHoldsTheCameraAndNeverTheClock()
        {
            const float slowed = 0.05f;
            foreach (float scale in new[] { 0f, slowed, 1f })
            {
                Assert.AreEqual(HitStopRules.Mode.Camera, HitStopRules.ModeFor(true, scale, false, slowed));
                Assert.AreEqual(HitStopRules.Mode.Camera, HitStopRules.ModeFor(true, scale, true, slowed));
            }
            Assert.AreEqual(HitStopRules.Mode.Clock, HitStopRules.ModeFor(false, 1f, false, slowed));
            Assert.AreEqual(HitStopRules.Mode.None, HitStopRules.ModeFor(false, 0f, false, slowed));
        }

        [Test]
        public void TheFieldOfViewCeilingLeavesEveryReachableKickWhole()
        {
            const float dartKick = 18f;
            Assert.GreaterOrEqual(ChaseFovKick.MaxFieldOfView, PlayerSettings.MaxFieldOfView + dartKick + CreatureFraming.MaxFovOffset);
        }
    }
}
