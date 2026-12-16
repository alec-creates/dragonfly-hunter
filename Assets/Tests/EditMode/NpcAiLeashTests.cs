using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class NpcAiLeashTests
    {
        // Custom tuning, home (0, 0): territory 10, evict margin 4 (intruder gone beyond 14), leash 20, return ends at 5.

        [Test]
        public void RivalDragonflyInsideTheTerritoryIsEvicted()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());

            NpcAiDecision decision = NpcAiFixtures.Tick(
                brain, NpcAiFixtures.Self(), 0.1f, NpcAiFixtures.Contact(9, NpcBugKind.Dragonfly, 6f, 0f));

            Assert.AreEqual(NpcAiState.Hunt, decision.State);
            Assert.AreEqual(NpcAiTargetReason.Intruder, decision.TargetReason);
            Assert.AreEqual(9, decision.TargetId);
            Assert.AreEqual(1f, decision.Direction.X, 1e-4f);
            Assert.AreEqual(0.9f, decision.Urgency, 1e-5f);
            Assert.IsFalse(decision.WantsStrike);
        }

        [Test]
        public void PlayerRivalIsEvictedLikeAnNpcOne()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());

            NpcAiDecision decision = NpcAiFixtures.Tick(
                brain, NpcAiFixtures.Self(), 0.1f, NpcAiFixtures.Contact(9, NpcBugKind.Dragonfly, 0f, -6f, isPlayer: true));

            Assert.AreEqual(NpcAiTargetReason.Intruder, decision.TargetReason);
            Assert.AreEqual(-1f, decision.Direction.Z, 1e-4f);
        }

        [Test]
        public void RivalOutsideTheTerritoryIsLeftAlone()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());

            // 11 m from home is outside territory 10.
            NpcAiDecision decision = NpcAiFixtures.Tick(
                brain, NpcAiFixtures.Self(), 0.1f, NpcAiFixtures.Contact(9, NpcBugKind.Dragonfly, 11f, 0f));

            Assert.AreEqual(NpcAiState.Patrol, decision.State);
        }

        [Test]
        public void OtherKindsAreIntrudersOnlyWhenTheBugChasesThem()
        {
            // For a moth a fly is neither prey nor a threat, so it is a pure "other kind".
            NpcAiContact fly = NpcAiFixtures.Contact(9, NpcBugKind.Fly, 6f, 0f);
            NpcAiSelf moth = NpcAiFixtures.Self(NpcBugKind.Moth);

            NpcAiBrain tolerant = NpcAiFixtures.Brain(NpcAiFixtures.Tuning(kind: NpcBugKind.Moth));
            Assert.AreEqual(NpcAiState.Patrol, NpcAiFixtures.Tick(tolerant, moth, 0.1f, fly).State);

            NpcAiBrain chasing = NpcAiFixtures.Brain(NpcAiFixtures.Tuning(kind: NpcBugKind.Moth, chasesOtherKinds: true));
            NpcAiDecision decision = NpcAiFixtures.Tick(chasing, moth, 0.1f, fly);
            Assert.AreEqual(NpcAiState.Hunt, decision.State);
            Assert.AreEqual(NpcAiTargetReason.Intruder, decision.TargetReason);
        }

        [Test]
        public void ChasingBugNeverEvictsKindsItCanHunt()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning(chasesOtherKinds: true));

            // Fly and moth are prey for a dragonfly. Sated, it ignores them rather than evicting them.
            Assert.AreEqual(NpcAiState.Patrol, NpcAiFixtures.Tick(
                brain, NpcAiFixtures.Self(), 0.1f,
                NpcAiFixtures.Contact(8, NpcBugKind.Fly, 4f, 0f), NpcAiFixtures.Contact(9, NpcBugKind.Moth, 6f, 0f)).State);
        }

        [Test]
        public void IntruderIsKeptUntilBeyondTheEvictMargin()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());
            NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(), 0.1f, NpcAiFixtures.Contact(9, NpcBugKind.Dragonfly, 6f, 0f));

            // 13 m is past the territory (10) but inside territory + margin (14): the chase continues.
            Assert.AreEqual(NpcAiState.Hunt, NpcAiFixtures.Tick(
                brain, NpcAiFixtures.Self(), 0.1f, NpcAiFixtures.Contact(9, NpcBugKind.Dragonfly, 13f, 0f)).State);

            // 14.5 m is gone, and the bug is inside its own territory, so it patrols.
            NpcAiDecision gone = NpcAiFixtures.Tick(
                brain, NpcAiFixtures.Self(), 0.1f, NpcAiFixtures.Contact(9, NpcBugKind.Dragonfly, 14.5f, 0f));
            Assert.AreEqual(NpcAiState.Patrol, gone.State);
            Assert.IsFalse(gone.HasTarget);
        }

        [Test]
        public void EvictionEndingOutsideTheTerritoryReturnsHome()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());
            NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(x: 12f), 0.1f, NpcAiFixtures.Contact(9, NpcBugKind.Dragonfly, 6f, 0f));
            Assert.AreEqual(NpcAiState.Hunt, brain.State);

            NpcAiDecision decision = NpcAiFixtures.Tick(
                brain, NpcAiFixtures.Self(x: 12f), 0.1f, NpcAiFixtures.Contact(9, NpcBugKind.Dragonfly, 15f, 0f));

            Assert.AreEqual(NpcAiState.Return, decision.State);
        }

        [Test]
        public void EvictionIsDroppedWhenSelfPassesTheLeash()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());
            NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(x: 6f), 0.1f, NpcAiFixtures.Contact(9, NpcBugKind.Dragonfly, 8f, 0f));
            Assert.AreEqual(NpcAiState.Hunt, brain.State);

            // 21 m from home is past the 20 m leash even though the intruder is still inside the territory.
            NpcAiDecision decision = NpcAiFixtures.Tick(
                brain, NpcAiFixtures.Self(x: 21f), 0.1f, NpcAiFixtures.Contact(9, NpcBugKind.Dragonfly, 9f, 0f));

            Assert.AreEqual(NpcAiState.Return, decision.State);
            Assert.IsFalse(decision.HasTarget);
        }

        [Test]
        public void ReturnIgnoresIntrudersUntilHomeIsReached()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());
            NpcAiContact intruder = NpcAiFixtures.Contact(9, NpcBugKind.Dragonfly, 3f, 0f);
            Assert.AreEqual(NpcAiState.Return, NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(x: 21f), 0.1f).State);

            // 12 m from home: back inside the leash, but not yet within the 5 m return distance.
            Assert.AreEqual(NpcAiState.Return, NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(x: 12f), 0.1f, intruder).State);

            // At 4 m the return is over and the intruder, 1 m away, is taken on.
            NpcAiDecision arrived = NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(x: 4f), 0.1f, intruder);
            Assert.AreEqual(NpcAiState.Hunt, arrived.State);
            Assert.AreEqual(NpcAiTargetReason.Intruder, arrived.TargetReason);
        }

        [Test]
        public void PreyLeashGrowsWithStarvation()
        {
            // Prey leash = 20 * (1 + 0.5 * aggression). Hunger 1 gives aggression 1, so 30 m.
            // Hunger 0.5 sits exactly on the threshold, so aggression 0 and the leash stays 20 m.
            Assert.AreEqual(NpcAiState.Hunt, PreyAfterWalkingTo25(hunger: 1f));
            Assert.AreEqual(NpcAiState.Return, PreyAfterWalkingTo25(hunger: 0.5f));
        }

        private static NpcAiState PreyAfterWalkingTo25(float hunger)
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());
            NpcAiState first = NpcAiFixtures.Tick(
                brain, NpcAiFixtures.Self(x: 15f, hunger: hunger), 0.1f, NpcAiFixtures.Contact(4, NpcBugKind.Fly, 17f, 0f)).State;
            Assert.AreEqual(NpcAiState.Hunt, first);

            // Self at 25 m: past the plain 20 m leash, inside the starving 30 m one. The fly stays 2 m ahead.
            return NpcAiFixtures.Tick(
                brain, NpcAiFixtures.Self(x: 25f, hunger: hunger), 0.1f, NpcAiFixtures.Contact(4, NpcBugKind.Fly, 27f, 0f)).State;
        }

        [Test]
        public void PreyBeyondTheEffectiveLeashIsNotAcquired()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());

            // Fly at 23 m from home, self at 21 m: prey leash at hunger 0.5 is 20 m, so the fly is out of bounds.
            NpcAiDecision decision = NpcAiFixtures.Tick(
                brain, NpcAiFixtures.Self(x: 21f, hunger: 0.5f), 0.1f, NpcAiFixtures.Contact(4, NpcBugKind.Fly, 23f, 0f));

            Assert.AreEqual(NpcAiState.Return, decision.State);
        }
    }
}
