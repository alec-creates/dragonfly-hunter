using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class DodgeReflexTests
    {
        private const float DashSpeed = 26f;

        private static NpcAiContact Rusher(float x, float approach, NpcBugKind kind = NpcBugKind.Dragonfly) =>
            NpcAiFixtures.Seen(2, kind, x, 0f, closingSpeed: approach, approachSpeed: approach);

        [Test]
        public void ARivalSidestepsADashAcrossItsLineTowardHome()
        {
            // Home is at +Z of the bug, the dash comes from +X.
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning(), homeZ: 5f);
            NpcAiDecision d = NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(), 0.02f, Rusher(8f, DashSpeed));
            Assert.AreEqual(NpcAiState.Flee, d.State);
            Assert.AreEqual(1f, d.Urgency);
            Assert.IsFalse(d.WantsStrike);
            Assert.AreEqual(0f, d.Direction.X, 1e-4f);
            Assert.AreEqual(1f, d.Direction.Z, 1e-4f);
        }

        [Test]
        public void FlyingCloserAtNormalSpeedOrDashingFromFarSetsNothingOff()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());
            Assert.AreNotEqual(NpcAiState.Flee, NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(), 0.02f, Rusher(8f, 9f)).State);
            Assert.AreNotEqual(NpcAiState.Flee, NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(), 0.02f, Rusher(10.5f, DashSpeed)).State);
        }

        [Test]
        public void AnUpgradedCruiseSetsNothingOffEvenWhileTheRivalChasesFlatOut()
        {
            // 9 m/s with half as much again from upgrades, met by the rival's own 8 m/s chase: closing at 21.5.
            const float Cruise = 13.5f;
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());
            NpcAiContact player = NpcAiFixtures.Seen(2, NpcBugKind.Dragonfly, 8f, 0f, closingSpeed: Cruise + 8f, approachSpeed: Cruise);
            Assert.AreNotEqual(NpcAiState.Flee, NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(), 0.02f, player).State);
            Assert.IsFalse(brain.IsDodging);
        }

        [TestCase(1f, false)]
        [TestCase(1.3f, false)]
        [TestCase(1.4f, true)]
        public void OnlyAFastBuildsSteepestDiveReadsAsADash(float speedScale, bool dodges)
        {
            // Looking straight down with descend held adds the 9 m/s cruise and the 6 m/s descent together.
            float dive = (9f + 6f) * speedScale;
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());
            NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(), 0.02f, Rusher(8f, dive));
            Assert.AreEqual(dodges, brain.IsDodging);
        }

        [TestCase(26f, TestName = "Double Dash")]
        [TestCase(34f, TestName = "Intercept, average")]
        [TestCase(46f, TestName = "Intercept, off the mark")]
        [TestCase(32f, TestName = "Intercept, holding")]
        public void EveryDashSetsItOffEvenFromARivalFlyingAway(float speed)
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());
            NpcAiContact player = NpcAiFixtures.Seen(2, NpcBugKind.Dragonfly, 8f, 0f, closingSpeed: speed - 10f, approachSpeed: speed);
            NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(), 0.02f, player);
            Assert.IsTrue(brain.IsDodging);
            NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(), DodgeReflex.DodgeSeconds + 0.01f);
            NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(), 0.02f);
            Assert.IsFalse(brain.IsDodging, "over once it has run");
        }

        [Test]
        public void ASecondDashInsideTheCooldownMeetsNoDodge()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());
            int dodging = 0;
            float firstEnd = -1f, secondStart = -1f;
            for (int i = 0; i < 160; i++)
            {
                bool dodge = NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(), 0.02f, Rusher(8f, DashSpeed)).State == NpcAiState.Flee;
                if (dodge && i * 0.02f < 1f) dodging++;
                if (!dodge && firstEnd < 0f) firstEnd = i * 0.02f;
                if (dodge && firstEnd >= 0f && secondStart < 0f) secondStart = i * 0.02f;
            }
            Assert.AreEqual(DodgeReflex.DodgeSeconds, dodging * 0.02f, 0.03f);
            Assert.AreEqual(DodgeReflex.CooldownSeconds, secondStart, 0.05f);
            Assert.Greater(secondStart - firstEnd, 2f, "an open window of over two seconds");
        }

        [Test]
        public void ADodgeDoesNotChangeWhatTheRivalWasDoing()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());
            NpcAiState before = NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(), 0.02f, Rusher(8f, 0f)).State;
            NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(), 0.02f, Rusher(8f, DashSpeed));
            Assert.AreEqual(before, brain.State);
            Assert.AreEqual(before, NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(), 0.5f, Rusher(8f, 0f)).State);
        }

        [Test]
        public void OnlyEvasiveBugsDodgeAndOnlyFromBugsThatCanHurtThem()
        {
            NpcAiBrain mantis = NpcAiFixtures.Brain(NpcBugKind.PrayingMantis, new NpcPlanePoint(0f, 0f), 1);
            Assert.AreNotEqual(NpcAiState.Flee,
                NpcAiFixtures.Tick(mantis, NpcAiFixtures.Self(NpcBugKind.PrayingMantis), 0.02f, Rusher(8f, DashSpeed)).State);
            NpcAiBrain rival = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());
            Assert.AreNotEqual(NpcAiState.Flee,
                NpcAiFixtures.Tick(rival, NpcAiFixtures.Self(), 0.02f, Rusher(8f, DashSpeed, NpcBugKind.Moth)).State);
        }
    }
}
