using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    /// <summary>Visibility and closing speed scale what the brain notices; see <see cref="NpcAiFixtures.Tuning"/> for the numbers.</summary>
    public class NpcAiVisibilityTests
    {
        private static NpcAiDecision Tick(NpcAiBrain brain, NpcAiSelf self, params NpcAiContact[] contacts) =>
            NpcAiFixtures.Tick(brain, self, 0.1f, contacts);

        [Test]
        public void LowVisibilityShrinksThePreyPickUpRange()
        {
            NpcAiSelf starving = NpcAiFixtures.Self(hunger: 1f);

            // Starving hunt radius is 12.
            Assert.AreEqual(NpcAiState.Hunt,
                Tick(NpcAiFixtures.Brain(NpcAiFixtures.Tuning()), starving, NpcAiFixtures.Seen(2, NpcBugKind.Fly, 10f, 0f)).State);
            // Half as visible: a fly at 10 m reads as 20 m away.
            Assert.AreNotEqual(NpcAiState.Hunt,
                Tick(NpcAiFixtures.Brain(NpcAiFixtures.Tuning()), starving, NpcAiFixtures.Seen(2, NpcBugKind.Fly, 10f, 0f, visibility: 0.5f)).State);
            Assert.AreEqual(NpcAiState.Hunt,
                Tick(NpcAiFixtures.Brain(NpcAiFixtures.Tuning()), starving, NpcAiFixtures.Seen(2, NpcBugKind.Fly, 5f, 0f, visibility: 0.5f)).State);
        }

        [Test]
        public void AChaseInProgressIsTrackedAtTheRealDistance()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());
            NpcAiSelf starving = NpcAiFixtures.Self(hunger: 1f);
            Tick(brain, starving, NpcAiFixtures.Seen(2, NpcBugKind.Fly, 10f, 0f));

            // The fly ducks into cover: still chased while inside the 20 m give-up distance.
            NpcAiDecision decision = Tick(brain, starving, NpcAiFixtures.Seen(2, NpcBugKind.Fly, 10f, 0f, visibility: BugVisibility.Floor));
            Assert.AreEqual(NpcAiState.Hunt, decision.State);
            Assert.AreEqual(2, decision.TargetId);
        }

        [Test]
        public void StrikeRangeUsesTheRealDistance()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());
            NpcAiDecision decision = Tick(brain, NpcAiFixtures.Self(hunger: 1f),
                NpcAiFixtures.Seen(2, NpcBugKind.Fly, 1.5f, 0f, visibility: BugVisibility.Floor));
            Assert.IsTrue(decision.WantsStrike);
        }

        [Test]
        public void NothingHidesBelowTheFloor()
        {
            // A zero visibility is read as the floor (0.2): a fly 2 m away reads as 10 m, inside the 12 m starving radius.
            NpcAiDecision decision = Tick(NpcAiFixtures.Brain(NpcAiFixtures.Tuning()), NpcAiFixtures.Self(hunger: 1f),
                NpcAiFixtures.Seen(2, NpcBugKind.Fly, 2f, 0f, visibility: 0f));
            Assert.AreEqual(NpcAiState.Hunt, decision.State);
        }

        [Test]
        public void ACamouflagedThreatIsNoticedLater()
        {
            // Flee radius 5. A mantis hunts dragonflies.
            Assert.AreEqual(NpcAiState.Flee,
                Tick(NpcAiFixtures.Brain(NpcAiFixtures.Tuning()), NpcAiFixtures.Self(), NpcAiFixtures.Seen(3, NpcBugKind.PrayingMantis, 4f, 0f)).State);
            Assert.AreNotEqual(NpcAiState.Flee,
                Tick(NpcAiFixtures.Brain(NpcAiFixtures.Tuning()), NpcAiFixtures.Self(),
                    NpcAiFixtures.Seen(3, NpcBugKind.PrayingMantis, 4f, 0f, visibility: 0.6f)).State);
        }

        [Test]
        public void AThreatClosingFastIsNoticedFartherOut()
        {
            NpcAiContact drifting = NpcAiFixtures.Seen(3, NpcBugKind.PrayingMantis, 6f, 0f);
            Assert.AreNotEqual(NpcAiState.Flee, Tick(NpcAiFixtures.Brain(NpcAiFixtures.Tuning()), NpcAiFixtures.Self(), drifting).State);

            // Full closing speed lifts the flee radius by half: 5 m becomes 7.5 m.
            NpcAiContact charging = NpcAiFixtures.Seen(3, NpcBugKind.PrayingMantis, 6f, 0f,
                closingSpeed: PredationRules.ClosingSpeedForFullThreat);
            Assert.AreEqual(NpcAiState.Flee, Tick(NpcAiFixtures.Brain(NpcAiFixtures.Tuning()), NpcAiFixtures.Self(), charging).State);

            // Moving away does not shrink the radius below the plain one.
            NpcAiContact leaving = NpcAiFixtures.Seen(3, NpcBugKind.PrayingMantis, 4f, 0f, closingSpeed: -10f);
            Assert.AreEqual(NpcAiState.Flee, Tick(NpcAiFixtures.Brain(NpcAiFixtures.Tuning()), NpcAiFixtures.Self(), leaving).State);
        }

        [Test]
        public void ADimIntruderAcrossTheTerritoryGoesUnnoticed()
        {
            // Territory 10, leash 20: an intruder is noticed out to 30 m at full visibility.
            NpcAiSelf self = NpcAiFixtures.Self(x: -9f);
            NpcAiDecision seen = Tick(NpcAiFixtures.Brain(NpcAiFixtures.Tuning()), self, NpcAiFixtures.Seen(4, NpcBugKind.Dragonfly, 8f, 0f));
            Assert.AreEqual(NpcAiTargetReason.Intruder, seen.TargetReason);

            NpcAiDecision unseen = Tick(NpcAiFixtures.Brain(NpcAiFixtures.Tuning()), self,
                NpcAiFixtures.Seen(4, NpcBugKind.Dragonfly, 8f, 0f, visibility: 0.5f));
            Assert.AreEqual(NpcAiTargetReason.None, unseen.TargetReason);
        }
    }
}
