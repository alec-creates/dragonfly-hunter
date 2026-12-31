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
        public void OnlyALoneUnpausedGameSlowsItsClock()
        {
            Assert.IsTrue(HitStopRules.MaySlowTime(false, 1f));
            Assert.IsFalse(HitStopRules.MaySlowTime(true, 1f), "A shared session keeps its clock, host or client.");
            Assert.IsFalse(HitStopRules.MaySlowTime(false, 0f), "A pause owns the clock.");
        }
    }
}
