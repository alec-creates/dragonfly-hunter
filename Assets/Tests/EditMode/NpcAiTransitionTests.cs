using System;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class NpcAiTransitionTests
    {
        // Custom tuning: home (0, 0), ring radius 10 * 0.5 = 5, so with phase 0 point 0 is (5, 0) and point 1 is (-5, 0).

        [Test]
        public void TerritorialBugStartsOnPatrolTowardTheFirstPoint()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());

            NpcAiDecision decision = NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(), 0.1f);

            Assert.AreEqual(NpcAiState.Patrol, decision.State);
            Assert.IsFalse(decision.HasTarget);
            Assert.AreEqual(1f, decision.Direction.X, 1e-4f);
            Assert.AreEqual(0f, decision.Direction.Z, 1e-4f);
            Assert.AreEqual(0.5f, decision.Urgency, 1e-5f);
        }

        [Test]
        public void ReachingThePatrolPointIdlesThenMovesToTheNextPoint()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());

            // 0.5 from point (5, 0) is inside ArriveRadius 1.
            NpcAiDecision arrived = NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(x: 4.5f), 0.5f);
            Assert.AreEqual(NpcAiState.Idle, arrived.State);
            Assert.AreEqual(0f, arrived.Direction.SqrMagnitude);
            Assert.AreEqual(0f, arrived.Urgency);

            // Rolled idle = 1 + 0.5 * (3 - 1) = 2 s. After 1 s it is still waiting.
            Assert.AreEqual(NpcAiState.Idle, NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(x: 4.5f), 1f).State);

            // At 2 s the wait is over and it heads for point 1 at (-5, 0): 9.5 away along -X.
            NpcAiDecision next = NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(x: 4.5f), 1f);
            Assert.AreEqual(NpcAiState.Patrol, next.State);
            Assert.AreEqual(-1f, next.Direction.X, 1e-4f);
        }

        [Test]
        public void FleeOverridesPatrol()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());

            NpcAiDecision decision = NpcAiFixtures.Tick(
                brain, NpcAiFixtures.Self(), 0.1f, NpcAiFixtures.Contact(7, NpcBugKind.PrayingMantis, 3f, 0f));

            Assert.AreEqual(NpcAiState.Flee, decision.State);
            Assert.AreEqual(NpcAiTargetReason.Threat, decision.TargetReason);
            Assert.AreEqual(7, decision.TargetId);
            Assert.AreEqual(-1f, decision.Direction.X, 1e-4f);
            // Urgency lerps 1 -> 0.5 over 0..8 m: t = 3 / 8 = 0.375, urgency = 1 - 0.5 * 0.375.
            Assert.AreEqual(0.8125f, decision.Urgency, 1e-4f);
        }

        [Test]
        public void FleeOverridesAHuntInProgress()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());
            NpcAiContact fly = NpcAiFixtures.Contact(2, NpcBugKind.Fly, 3f, 0f);
            Assert.AreEqual(NpcAiState.Hunt, NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(hunger: 1f), 0.1f, fly).State);

            NpcAiDecision decision = NpcAiFixtures.Tick(
                brain, NpcAiFixtures.Self(hunger: 1f), 0.1f, fly, NpcAiFixtures.Contact(3, NpcBugKind.PrayingMantis, 0f, 4f));

            Assert.AreEqual(NpcAiState.Flee, decision.State);
            Assert.AreEqual(3, decision.TargetId);
        }

        [Test]
        public void FleeHoldsForTheMinimumTimeOnTheLastHeading()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());
            NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(), 0.5f, NpcAiFixtures.Contact(7, NpcBugKind.PrayingMantis, 3f, 0f));

            // Threat gone from view. MinFleeSeconds 2: ticks at 0.5, 1.0 and 1.5 s still flee.
            for (int i = 0; i < 3; i++)
            {
                NpcAiDecision holding = NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(), 0.5f);
                Assert.AreEqual(NpcAiState.Flee, holding.State);
                Assert.IsFalse(holding.HasTarget);
                Assert.AreEqual(-1f, holding.Direction.X, 1e-4f);
                Assert.AreEqual(0.5f, holding.Urgency, 1e-5f);
            }

            // The fourth tick reaches 2.0 s, so the flee is over and the bug is back on patrol inside its territory.
            Assert.AreEqual(NpcAiState.Patrol, NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(), 0.5f).State);
        }

        [Test]
        public void FleeContinuesUntilTheThreatIsBeyondTheSafeRadius()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning(minFleeSeconds: 0f));
            NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(), 0.1f, NpcAiFixtures.Contact(7, NpcBugKind.PrayingMantis, 3f, 0f));

            // 7 m is outside FleeRadius 5 but inside FleeSafeRadius 8.
            Assert.AreEqual(NpcAiState.Flee, NpcAiFixtures.Tick(
                brain, NpcAiFixtures.Self(), 0.1f, NpcAiFixtures.Contact(7, NpcBugKind.PrayingMantis, 7f, 0f)).State);

            Assert.AreEqual(NpcAiState.Patrol, NpcAiFixtures.Tick(
                brain, NpcAiFixtures.Self(), 0.1f, NpcAiFixtures.Contact(7, NpcBugKind.PrayingMantis, 9f, 0f)).State);
        }

        [Test]
        public void FleeEndingOutsideTheTerritoryReturnsHome()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning(minFleeSeconds: 0f));
            // Self at (15, 0) is outside territory 10 but inside leash 20; the mantis is 3 m away.
            NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(x: 15f), 0.1f, NpcAiFixtures.Contact(7, NpcBugKind.PrayingMantis, 18f, 0f));

            NpcAiDecision decision = NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(x: 15f), 0.1f);

            Assert.AreEqual(NpcAiState.Return, decision.State);
            Assert.AreEqual(-1f, decision.Direction.X, 1e-4f);
            Assert.AreEqual(0.7f, decision.Urgency, 1e-5f);
        }

        [Test]
        public void ReturnEndsWithinHalfTheTerritoryAndResumesPatrol()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());
            Assert.AreEqual(NpcAiState.Return, NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(x: 21f), 0.1f).State);

            // Arrival is max(ArriveRadius 1, 10 * 0.5) = 5 m from home. 6 m is still returning; 3 m is 2 m from point 0, so it patrols.
            Assert.AreEqual(NpcAiState.Return, NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(x: 6f), 0.1f).State);
            Assert.AreEqual(NpcAiState.Patrol, NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(x: 3f), 0.1f).State);
        }

        [Test]
        public void HuntKeepsItsPreyInsteadOfSwitchingToANearerOne()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());
            NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(hunger: 1f), 0.1f, NpcAiFixtures.Contact(5, NpcBugKind.Fly, 3f, 0f));

            NpcAiDecision decision = NpcAiFixtures.Tick(
                brain, NpcAiFixtures.Self(hunger: 1f), 0.1f,
                NpcAiFixtures.Contact(5, NpcBugKind.Fly, 3.5f, 0f), NpcAiFixtures.Contact(6, NpcBugKind.Fly, 1f, 0f));

            Assert.AreEqual(5, decision.TargetId);
        }

        [Test]
        public void HuntDropsPreyThatLeavesTheContactList()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());
            NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(hunger: 1f), 0.1f, NpcAiFixtures.Contact(5, NpcBugKind.Fly, 3f, 0f));

            NpcAiDecision decision = NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(hunger: 1f), 0.1f);

            Assert.AreEqual(NpcAiState.Patrol, decision.State);
            Assert.IsFalse(decision.HasTarget);
        }

        [Test]
        public void HuntDropsPreyBeyondTheGiveUpDistance()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());
            NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(hunger: 1f), 0.1f, NpcAiFixtures.Contact(5, NpcBugKind.Fly, 3f, 0f));

            // Starving give-up is 20 m (aggression 1). 19 keeps the hunt, 21 drops it.
            Assert.AreEqual(NpcAiState.Hunt, NpcAiFixtures.Tick(
                brain, NpcAiFixtures.Self(hunger: 1f), 0.1f, NpcAiFixtures.Contact(5, NpcBugKind.Fly, 19f, 0f)).State);
            Assert.AreEqual(NpcAiState.Patrol, NpcAiFixtures.Tick(
                brain, NpcAiFixtures.Self(hunger: 1f), 0.1f, NpcAiFixtures.Contact(5, NpcBugKind.Fly, 21f, 0f)).State);
        }

        [Test]
        public void MantisIdlesWithNoPrey()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcBugKind.PrayingMantis, new NpcPlanePoint(0f, 0f), 1);

            NpcAiDecision decision = NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(NpcBugKind.PrayingMantis, hunger: 1f), 0.5f);

            Assert.AreEqual(NpcAiState.Idle, decision.State);
            Assert.AreEqual(0f, decision.Direction.SqrMagnitude);
            Assert.AreEqual(0, brain.PatrolPointCount);
        }

        [Test]
        public void MantisStalksPreyThenHoldsStillInsideTheAmbushRadius()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcBugKind.PrayingMantis, new NpcPlanePoint(0f, 0f), 1);
            NpcAiSelf self = NpcAiFixtures.Self(NpcBugKind.PrayingMantis, hunger: 1f);

            // Starving: hunt (stalk) radius 8, ambush radius 2.5. A moth at 9 m is ignored.
            Assert.AreEqual(NpcAiState.Idle, NpcAiFixtures.Tick(brain, self, 0.1f, NpcAiFixtures.Contact(2, NpcBugKind.Moth, 9f, 0f)).State);

            // At 5 m it creeps toward the moth at the starving hunt urgency, and does not strike.
            NpcAiDecision stalk = NpcAiFixtures.Tick(brain, self, 0.1f, NpcAiFixtures.Contact(2, NpcBugKind.Moth, 5f, 0f));
            Assert.AreEqual(NpcAiState.Hunt, stalk.State);
            Assert.AreEqual(NpcAiTargetReason.Prey, stalk.TargetReason);
            Assert.AreEqual(1f, stalk.Direction.X, 1e-5f);
            Assert.AreEqual(NpcAiTuning.CreateDefault(NpcBugKind.PrayingMantis).HuntUrgencyStarving, stalk.Urgency, 1e-5f);
            Assert.IsFalse(stalk.WantsStrike);

            // Inside 2.5 m it freezes and lets the prey come.
            NpcAiDecision freeze = NpcAiFixtures.Tick(brain, self, 0.1f, NpcAiFixtures.Contact(2, NpcBugKind.Moth, 2f, 0f));
            Assert.AreEqual(NpcAiState.Hunt, freeze.State);
            Assert.AreEqual(0f, freeze.Direction.SqrMagnitude);
            Assert.AreEqual(0f, freeze.Urgency);
        }

        [Test]
        public void MantisCreepsUpOnRestingPreyUntilItCanStrike()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcBugKind.PrayingMantis, new NpcPlanePoint(0f, 0f), 1);
            NpcAiSelf ready = NpcAiFixtures.Self(NpcBugKind.PrayingMantis, hunger: 1f, isAmbushReady: true);

            // At 2 m a passing dragonfly would be waited for. A resting one is crept up on.
            NpcAiDecision creep = NpcAiFixtures.Tick(brain, ready, 0.1f, NpcAiFixtures.Seen(2, NpcBugKind.Dragonfly, 2f, 0f, isStill: true));
            Assert.Greater(creep.Urgency, 0f);
            Assert.AreEqual(1f, creep.Direction.X, 1e-5f);
            Assert.IsFalse(creep.WantsStrike);

            // Strike radius 1.5: it may strike from there, and stops closer in (0.9 m).
            Assert.IsTrue(NpcAiFixtures.Tick(brain, ready, 0.1f, NpcAiFixtures.Seen(2, NpcBugKind.Dragonfly, 1.4f, 0f, isStill: true)).WantsStrike);
            NpcAiDecision close = NpcAiFixtures.Tick(brain, ready, 0.1f, NpcAiFixtures.Seen(2, NpcBugKind.Dragonfly, 0.8f, 0f, isStill: true));
            Assert.AreEqual(0f, close.Urgency);
            Assert.IsTrue(close.WantsStrike);
        }

        [Test]
        public void AnAmbusherWhoseHuntRadiusIsInsideTheAmbushRadiusNeverStalks()
        {
            NpcAiTuning tuning = NpcAiFixtures.Tuning(
                kind: NpcBugKind.PrayingMantis, isTerritorial: false, isAmbusher: true, patrolPointCount: 0,
                huntRadiusSated: 2f, huntRadiusStarving: 2f, giveUpDistanceSated: 3f, giveUpDistanceStarving: 3f,
                ambushRadius: 2.5f, strikeRadius: 1.5f, fleeRadius: 0f, fleeSafeRadius: 0f);
            NpcAiBrain brain = NpcAiFixtures.Brain(tuning);
            NpcAiSelf self = NpcAiFixtures.Self(NpcBugKind.PrayingMantis, hunger: 1f);

            Assert.AreEqual(NpcAiState.Idle, NpcAiFixtures.Tick(brain, self, 0.1f, NpcAiFixtures.Contact(2, NpcBugKind.Moth, 3f, 0f)).State);
            NpcAiDecision decision = NpcAiFixtures.Tick(brain, self, 0.1f, NpcAiFixtures.Contact(2, NpcBugKind.Moth, 2.4f, 0f));
            Assert.AreEqual(NpcAiState.Hunt, decision.State);
            Assert.AreEqual(0f, decision.Urgency);
        }

        [Test]
        public void MantisStrikesOnlyWhenAmbushReadyAndInsideStrikeRadius()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcBugKind.PrayingMantis, new NpcPlanePoint(0f, 0f), 1);
            NpcAiContact nearMoth = NpcAiFixtures.Contact(2, NpcBugKind.Moth, 1f, 0f);

            // Strike radius 1.5: the moth at 1 m is close enough, but the lunge must be ready.
            Assert.IsFalse(NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(NpcBugKind.PrayingMantis, hunger: 1f), 0.1f, nearMoth).WantsStrike);
            Assert.IsTrue(NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(NpcBugKind.PrayingMantis, hunger: 1f, isAmbushReady: true), 0.1f, nearMoth).WantsStrike);

            // Ready, but a moth at 2 m is outside the 1.5 m strike radius.
            NpcAiDecision far = NpcAiFixtures.Tick(
                brain, NpcAiFixtures.Self(NpcBugKind.PrayingMantis, hunger: 1f, isAmbushReady: true), 0.1f,
                NpcAiFixtures.Contact(2, NpcBugKind.Moth, 2f, 0f));
            Assert.AreEqual(NpcAiState.Hunt, far.State);
            Assert.IsFalse(far.WantsStrike);
        }

        [Test]
        public void DragonflyStrikesWithoutNeedingAnAmbush()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());

            // Strike radius 2, fly at 2 m, no ambush flag set.
            NpcAiDecision decision = NpcAiFixtures.Tick(
                brain, NpcAiFixtures.Self(hunger: 1f), 0.1f, NpcAiFixtures.Contact(2, NpcBugKind.Fly, 2f, 0f));

            Assert.IsTrue(decision.WantsStrike);
        }

        [Test]
        public void MothFleesADragonflyButNotAnotherMoth()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcBugKind.Moth, new NpcPlanePoint(0f, 0f), 1);
            NpcAiSelf self = NpcAiFixtures.Self(NpcBugKind.Moth);

            // Default moth flee radius is 6, so both contacts at 4 m are in range.
            Assert.AreEqual(NpcAiState.Patrol, NpcAiFixtures.Tick(brain, self, 0.1f, NpcAiFixtures.Contact(2, NpcBugKind.Moth, 4f, 0f)).State);
            Assert.AreEqual(NpcAiState.Flee, NpcAiFixtures.Tick(brain, self, 0.1f, NpcAiFixtures.Contact(3, NpcBugKind.Dragonfly, 4f, 0f)).State);
        }

        [Test]
        public void GrazerThatFledOutOfItsPatchKeepsGrazingInsteadOfReturning()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcBugKind.Moth, new NpcPlanePoint(0f, 0f), 1);
            // Moth territory is 10 m. It ends up 30 m out, then the dragonfly leaves its 10 m safe radius.
            NpcAiSelf farOut = NpcAiFixtures.Self(NpcBugKind.Moth, x: 30f);
            Assert.AreEqual(NpcAiState.Flee, NpcAiFixtures.Tick(brain, farOut, 0.1f, NpcAiFixtures.Contact(3, NpcBugKind.Dragonfly, 32f, 0f)).State);

            NpcAiDecision after = NpcAiFixtures.Tick(brain, farOut, 5f);

            Assert.AreEqual(NpcAiState.Patrol, after.State);
        }

        [Test]
        public void DeadSelfHoldsAndKeepsItsMemory()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());
            Assert.AreEqual(NpcAiState.Patrol, NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(), 0.1f).State);

            NpcAiDecision dead = NpcAiFixtures.Tick(
                brain, NpcAiFixtures.Self(isAlive: false), 0.1f, NpcAiFixtures.Contact(7, NpcBugKind.PrayingMantis, 3f, 0f));

            Assert.AreEqual(NpcAiState.Patrol, dead.State);
            Assert.AreEqual(0f, dead.Direction.SqrMagnitude);
            Assert.AreEqual(0f, dead.Urgency);
            Assert.IsFalse(dead.WantsStrike);
            Assert.AreEqual(NpcAiState.Patrol, brain.State);
        }

        [Test]
        public void KindMismatchThrows()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());
            NpcAiContact[] none = Array.Empty<NpcAiContact>();
            NpcAiSelf moth = NpcAiFixtures.Self(NpcBugKind.Moth);

            Assert.Throws<InvalidOperationException>(() => brain.Tick(0.1f, moth, none));
        }

        [Test]
        public void BadDeltaTimeStillSensesButDoesNotAdvanceTimers()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());
            NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(x: 4.5f), 0.5f);
            Assert.AreEqual(NpcAiState.Idle, brain.State);

            // Idle needs 2 s. NaN and negative deltas add nothing, so it never finishes.
            for (int i = 0; i < 5; i++)
            {
                NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(x: 4.5f), float.NaN);
                NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(x: 4.5f), -1f);
            }
            Assert.AreEqual(NpcAiState.Idle, brain.State);

            NpcAiDecision flee = NpcAiFixtures.Tick(
                brain, NpcAiFixtures.Self(x: 4.5f), float.NaN, NpcAiFixtures.Contact(7, NpcBugKind.PrayingMantis, 6.5f, 0f));
            Assert.AreEqual(NpcAiState.Flee, flee.State);
        }

        [Test]
        public void ContactsThatCannotBeUsedAreSkipped()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());
            NpcAiSelf self = NpcAiFixtures.Self(id: 1, lineageId: 9);

            NpcAiDecision decision = NpcAiFixtures.Tick(
                brain, self, 0.1f,
                NpcAiFixtures.Contact(2, NpcBugKind.PrayingMantis, 3f, 0f, isAlive: false),
                NpcAiFixtures.Contact(1, NpcBugKind.PrayingMantis, 3f, 0f),
                NpcAiFixtures.Contact(3, NpcBugKind.PrayingMantis, 3f, 0f, lineageId: 9),
                NpcAiFixtures.Contact(4, NpcBugKind.PrayingMantis, float.NaN, 0f));

            Assert.AreEqual(NpcAiState.Patrol, decision.State);
        }
    }
}
