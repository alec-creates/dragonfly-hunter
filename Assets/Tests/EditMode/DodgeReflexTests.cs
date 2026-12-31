using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class DodgeReflexTests
    {
        private const float DashSpeed = 26f;

        private static NpcAiContact Rusher(float x, float closing, NpcBugKind kind = NpcBugKind.Dragonfly) =>
            NpcAiFixtures.Seen(2, kind, x, 0f, closingSpeed: closing);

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
            // The player's 9 m/s cruise and the rival's own 8 m/s chase add up to 17.
            Assert.AreNotEqual(NpcAiState.Flee, NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(), 0.02f, Rusher(8f, 17f)).State);
            Assert.AreNotEqual(NpcAiState.Flee, NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(), 0.02f, Rusher(10.5f, DashSpeed)).State);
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
