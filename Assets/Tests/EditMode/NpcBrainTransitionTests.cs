using System;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class NpcBrainTransitionTests
    {
        [Test]
        public void EmptySnapshotUsesTheCalmStateForEachSpecies()
        {
            AssertCalm(SpeciesId.Dragonfly, NpcBehaviorState.Wander, NpcIntent.Wander);
            AssertCalm(SpeciesId.Moth, NpcBehaviorState.Forage, NpcIntent.Forage);
            AssertCalm(SpeciesId.PrayingMantis, NpcBehaviorState.Wander, NpcIntent.Wander);
        }

        [Test]
        public void EmptySpanDoesNotThrow()
        {
            NpcBrain brain = NpcFixtures.Brain(SpeciesId.Moth);
            NpcDecision decision = brain.Tick(0.1f, NpcFixtures.Self(SpeciesId.Moth), default(ReadOnlySpan<NearbyBugSnapshot>));

            Assert.AreEqual(NpcBehaviorState.Forage, decision.State);
            Assert.IsFalse(decision.HasTarget);
            NpcFixtures.AssertUnit(decision.Direction);
        }

        [Test]
        public void ZeroDeltaStillSelectsATarget()
        {
            NpcDecision decision = Hunt(0f, 5f);

            Assert.AreEqual(NpcBehaviorState.Hunt, decision.State);
            Assert.AreEqual(NpcIntent.Approach, decision.Intent);
            Assert.IsTrue(decision.HasTarget);
            Assert.AreEqual(2, decision.TargetId);
        }

        [Test]
        public void DragonflyApproachesOutsideStrikeRangeAndStrikesInsideIt()
        {
            NpcDecision approach = Hunt(0.1f, 5f);
            // span = 8 - 3, t = (8 - 5) / 5 = 0.6, urgency = 0.45 + 0.4 * 0.6
            Assert.AreEqual(NpcIntent.Approach, approach.Intent);
            Assert.AreEqual(0.69f, approach.Urgency, 0.001f);
            Assert.AreEqual(1f, approach.Direction.X, 1e-5f);

            NpcDecision strike = Hunt(0.1f, 2f);
            Assert.AreEqual(NpcBehaviorState.Hunt, strike.State);
            Assert.AreEqual(NpcIntent.Strike, strike.Intent);
            Assert.AreEqual(1f, strike.Urgency, 1e-5f);
            Assert.IsFalse(NpcFixtures.Self(SpeciesId.Dragonfly).IsLungeReady);
        }

        [Test]
        public void HuntHoldsAcrossTheOuterBandAndDropsAfterTheLeash()
        {
            NpcBrain brain = NpcFixtures.Brain(SpeciesId.Dragonfly);
            NpcSelfState self = NpcFixtures.Self(SpeciesId.Dragonfly);
            int changes = 0;
            NpcBehaviorState seen = brain.State;

            for (int i = 0; i < 30; i++)
            {
                float distance = i % 2 == 0 ? 7f : 9.5f;
                NpcDecision decision = NpcFixtures.Tick(brain, self, 0.1f, NpcFixtures.Bug(2, SpeciesId.Moth, distance));
                if (decision.State != seen) changes++;
                seen = decision.State;
            }

            Assert.AreEqual(1, changes);
            Assert.AreEqual(NpcBehaviorState.Hunt, seen);

            NpcBrain quiet = NpcFixtures.Brain(SpeciesId.Dragonfly);
            NpcBehaviorState stayed = quiet.State;
            for (int i = 0; i < 30; i++)
            {
                float distance = i % 2 == 0 ? 8.5f : 9.5f;
                stayed = NpcFixtures.Tick(quiet, self, 0.1f, NpcFixtures.Bug(2, SpeciesId.Moth, distance)).State;
            }

            Assert.AreEqual(NpcBehaviorState.Wander, stayed);
        }

        [Test]
        public void HuntCoastsThroughDwellAfterThePreyLeavesThenReturnsToWander()
        {
            NpcBrain brain = NpcFixtures.Brain(SpeciesId.Dragonfly);
            NpcSelfState self = NpcFixtures.Self(SpeciesId.Dragonfly);
            NpcDecision entered = NpcFixtures.Tick(brain, self, 0.1f, NpcFixtures.Bug(2, SpeciesId.Moth, 5f));
            Assert.AreEqual(NpcBehaviorState.Hunt, entered.State);

            NpcDecision coast = NpcFixtures.Tick(brain, self, 0.7f);
            Assert.AreEqual(NpcBehaviorState.Hunt, coast.State);
            Assert.AreEqual(NpcIntent.Approach, coast.Intent);
            Assert.IsFalse(coast.HasTarget);
            Assert.AreEqual(1f, coast.Direction.X, 1e-5f);

            NpcDecision dropped = NpcFixtures.Tick(brain, self, 0f);
            Assert.AreEqual(NpcBehaviorState.Wander, dropped.State);
            Assert.IsFalse(dropped.HasTarget);
        }

        [Test]
        public void FleeHoldsAcrossTheOuterBandAfterDwellWouldHaveExpired()
        {
            NpcBrain brain = NpcFixtures.Brain(SpeciesId.Dragonfly);
            NpcSelfState self = NpcFixtures.Self(SpeciesId.Dragonfly);
            int changes = 0;
            NpcBehaviorState seen = brain.State;

            for (int i = 0; i < 30; i++)
            {
                float distance = i % 2 == 0 ? 5.5f : 7.5f;
                NpcDecision decision = NpcFixtures.Tick(
                    brain,
                    self,
                    0.1f,
                    NpcFixtures.Bug(4, SpeciesId.PrayingMantis, distance));
                if (decision.State != seen) changes++;
                seen = decision.State;
                Assert.AreEqual(-1f, decision.Direction.X, 1e-5f);
            }

            Assert.AreEqual(1, changes);
            Assert.AreEqual(NpcBehaviorState.Flee, seen);

            NpcBrain calm = NpcFixtures.Brain(SpeciesId.Dragonfly);
            NpcBehaviorState stayed = calm.State;
            for (int i = 0; i < 30; i++)
            {
                float distance = i % 2 == 0 ? 6.5f : 7.5f;
                stayed = NpcFixtures.Tick(calm, self, 0.1f, NpcFixtures.Bug(4, SpeciesId.PrayingMantis, distance)).State;
            }

            Assert.AreEqual(NpcBehaviorState.Wander, stayed);
        }

        [Test]
        public void FastClosingPredatorOutsideTheFleeRadiusStillStartsAFlee()
        {
            NpcSelfState self = NpcFixtures.Self(SpeciesId.Dragonfly);
            NpcDecision slow = NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.Dragonfly),
                self,
                0f,
                NpcFixtures.Bug(4, SpeciesId.PrayingMantis, 7.2f, closingSpeed: 0f));
            NpcDecision closing = NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.Dragonfly),
                self,
                0f,
                NpcFixtures.Bug(4, SpeciesId.PrayingMantis, 7.2f, closingSpeed: PredationRules.ClosingSpeedForFullThreat));

            Assert.AreEqual(NpcBehaviorState.Wander, slow.State);
            Assert.AreEqual(NpcBehaviorState.Flee, closing.State);
            Assert.AreEqual(4, closing.TargetId);
            Assert.Greater(closing.Urgency, 0.5f);
        }

        [Test]
        public void FleeCoastsUntilDwellElapsesThenDropsOnceTheLeashIsClear()
        {
            NpcBrain brain = NpcFixtures.Brain(SpeciesId.Dragonfly);
            NpcSelfState self = NpcFixtures.Self(SpeciesId.Dragonfly);
            NpcFixtures.Tick(brain, self, float.NaN, NpcFixtures.Bug(4, SpeciesId.PrayingMantis, 4f));

            NpcDecision still = NpcFixtures.Tick(brain, self, 0.7f);
            Assert.AreEqual(NpcBehaviorState.Flee, still.State);
            Assert.IsFalse(still.HasTarget);
            Assert.AreEqual(-1f, still.Direction.X, 1e-5f);

            NpcDecision later = NpcFixtures.Tick(brain, self, 0.1f);
            Assert.AreEqual(NpcBehaviorState.Flee, later.State);

            NpcDecision dropped = NpcFixtures.Tick(brain, self, 0f);
            Assert.AreEqual(NpcBehaviorState.Wander, dropped.State);
        }

        [Test]
        public void NegativeDeltaDoesNotAdvanceDwell()
        {
            NpcBrain brain = NpcFixtures.Brain(SpeciesId.Dragonfly);
            NpcSelfState self = NpcFixtures.Self(SpeciesId.Dragonfly);
            NpcFixtures.Tick(brain, self, 0.1f, NpcFixtures.Bug(4, SpeciesId.PrayingMantis, 4f));

            NpcDecision decision = NpcFixtures.Tick(brain, self, -5f);
            Assert.AreEqual(NpcBehaviorState.Flee, decision.State);
        }

        [Test]
        public void FleeBeatsAMothAlreadyInStrikeRange()
        {
            NpcDecision decision = NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.Dragonfly),
                NpcFixtures.Self(SpeciesId.Dragonfly),
                0f,
                NpcFixtures.Bug(2, SpeciesId.Moth, 1f),
                NpcFixtures.Bug(4, SpeciesId.PrayingMantis, 5f));

            Assert.AreEqual(NpcBehaviorState.Flee, decision.State);
            Assert.AreEqual(NpcIntent.Flee, decision.Intent);
            Assert.AreEqual(4, decision.TargetId);
        }

        [Test]
        public void PredatorExactlyAtAwarenessStillFleesWithThrottle()
        {
            // PredationRules reports 0 at the awareness edge. A moth's flee radius is that same edge,
            // so the brain keeps a distance throttle instead of ordering a flee with zero urgency.
            NpcDecision decision = NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.Moth),
                NpcFixtures.Self(SpeciesId.Moth),
                0f,
                NpcFixtures.Bug(3, SpeciesId.Dragonfly, PredationRules.DefaultAwarenessRadius));

            Assert.AreEqual(NpcBehaviorState.Flee, decision.State);
            Assert.Greater(decision.Urgency, 0f);
            Assert.LessOrEqual(decision.Urgency, 1f);
            Assert.AreEqual(-1f, decision.Direction.X, 1e-5f);
        }

        [Test]
        public void MothFleesAndNeverHunts()
        {
            NpcDecision decision = NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.Moth),
                NpcFixtures.Self(SpeciesId.Moth),
                0f,
                NpcFixtures.Bug(3, SpeciesId.Dragonfly, 4f));

            Assert.AreEqual(NpcBehaviorState.Flee, decision.State);
            Assert.AreEqual(3, decision.TargetId);
            Assert.AreEqual(0.5f, decision.Urgency, 0.0001f);
        }

        [Test]
        public void MantisStalksThenAmbushesAndDoesNotFlee()
        {
            NpcBrain brain = NpcFixtures.Brain(SpeciesId.PrayingMantis);
            NpcSelfState self = NpcFixtures.Self(SpeciesId.PrayingMantis);
            NpcDecision stalk = NpcFixtures.Tick(brain, self, 0.1f, NpcFixtures.Bug(3, SpeciesId.Dragonfly, 6f));

            Assert.AreEqual(NpcBehaviorState.Stalk, stalk.State);
            Assert.AreEqual(NpcIntent.Approach, stalk.Intent);
            Assert.AreEqual(3, stalk.TargetId);
            Assert.Greater(stalk.Urgency, 0f);
            Assert.Less(stalk.Urgency, NpcSpeciesDecisionTuning.StalkApproachMaxUrgency);

            NpcDecision ambush = NpcFixtures.Tick(brain, self, 0.1f, NpcFixtures.Bug(3, SpeciesId.Dragonfly, 3f));
            Assert.AreEqual(NpcBehaviorState.Ambush, ambush.State);
            Assert.AreEqual(NpcIntent.Hold, ambush.Intent);
            Assert.AreEqual(0f, ambush.Urgency, 1e-5f);
            Assert.AreEqual(0f, ambush.Direction.SqrMagnitude, 1e-5f);
            Assert.AreEqual(3, ambush.TargetId);
        }

        [Test]
        public void AmbushHoldsThroughLeashJitterAndDwellThenReturnsToStalk()
        {
            NpcBrain brain = NpcFixtures.Brain(SpeciesId.PrayingMantis);
            NpcSelfState self = NpcFixtures.Self(SpeciesId.PrayingMantis);
            NpcFixtures.Tick(brain, self, 0.1f, NpcFixtures.Bug(3, SpeciesId.Dragonfly, 3f));

            NpcDecision poked = NpcFixtures.Tick(brain, self, 0.1f, NpcFixtures.Bug(3, SpeciesId.Dragonfly, 7f));
            Assert.AreEqual(NpcBehaviorState.Ambush, poked.State);

            NpcDecision held = NpcFixtures.Tick(brain, self, 2f, NpcFixtures.Bug(3, SpeciesId.Dragonfly, 4.8f));
            Assert.AreEqual(NpcBehaviorState.Ambush, held.State);
            Assert.AreEqual(NpcIntent.Hold, held.Intent);
            Assert.AreEqual(3, held.TargetId);

            NpcDecision stalk = NpcFixtures.Tick(brain, self, 0.1f, NpcFixtures.Bug(3, SpeciesId.Dragonfly, 7f));
            Assert.AreEqual(NpcBehaviorState.Stalk, stalk.State);
            Assert.AreEqual(NpcIntent.Approach, stalk.Intent);
        }

        [Test]
        public void MantisStrikesOnlyWhenTheLungeIsReadyAndThePreyIsInReach()
        {
            NearbyBugSnapshot prey = NpcFixtures.Bug(3, SpeciesId.Dragonfly, 2f);
            NpcDecision waiting = NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.PrayingMantis),
                NpcFixtures.Self(SpeciesId.PrayingMantis),
                0f,
                prey);
            NpcDecision striking = NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.PrayingMantis),
                NpcFixtures.Self(SpeciesId.PrayingMantis, isLungeReady: true),
                0f,
                prey);

            Assert.AreEqual(NpcBehaviorState.Ambush, waiting.State);
            Assert.AreEqual(NpcIntent.Hold, waiting.Intent);
            Assert.AreEqual(3, waiting.TargetId);

            Assert.AreEqual(NpcBehaviorState.Ambush, striking.State);
            Assert.AreEqual(NpcIntent.Strike, striking.Intent);
            Assert.AreEqual(1f, striking.Urgency, 1e-5f);
            Assert.AreEqual(1f, striking.Direction.X, 1e-5f);
            Assert.AreEqual(3, striking.TargetId);
        }

        [Test]
        public void CanFleeAndCanHuntFlagsGateTheFoodChain()
        {
            NpcSpeciesDecisionTuning dragonfly = NpcSpeciesDecisionTuning.CreateDefault(SpeciesId.Dragonfly);
            NpcBrain noFlee = NpcFixtures.Brain(NpcFixtures.Copy(dragonfly, canFlee: false));
            NpcDecision hunting = NpcFixtures.Tick(
                noFlee,
                NpcFixtures.Self(SpeciesId.Dragonfly),
                0f,
                NpcFixtures.Bug(4, SpeciesId.PrayingMantis, 2f),
                NpcFixtures.Bug(2, SpeciesId.Moth, 4f));
            Assert.AreEqual(NpcBehaviorState.Hunt, hunting.State);
            Assert.AreEqual(2, hunting.TargetId);

            NpcBrain noHunt = NpcFixtures.Brain(NpcFixtures.Copy(dragonfly, canHunt: false));
            NpcDecision wandering = NpcFixtures.Tick(
                noHunt,
                NpcFixtures.Self(SpeciesId.Dragonfly),
                0f,
                NpcFixtures.Bug(2, SpeciesId.Moth, 2f));
            Assert.AreEqual(NpcBehaviorState.Wander, wandering.State);
            Assert.IsFalse(wandering.HasTarget);
        }

        [Test]
        public void DeadTickHoldsWithoutErasingTheHunt()
        {
            NpcBrain brain = NpcFixtures.Brain(SpeciesId.Dragonfly);
            NpcSelfState alive = NpcFixtures.Self(SpeciesId.Dragonfly);
            NpcFixtures.Tick(brain, alive, 0f, NpcFixtures.Bug(2, SpeciesId.Moth, 4f));

            NpcDecision dead = NpcFixtures.Tick(brain, NpcFixtures.Self(SpeciesId.Dragonfly, isAlive: false), 5f);
            Assert.AreEqual(NpcIntent.Hold, dead.Intent);
            Assert.AreEqual(0f, dead.Urgency, 1e-5f);
            Assert.IsFalse(dead.HasTarget);
            Assert.AreEqual(NpcBehaviorState.Hunt, dead.State);

            NpcDecision resumed = NpcFixtures.Tick(brain, alive, 0f);
            Assert.AreEqual(NpcBehaviorState.Hunt, resumed.State);
        }

        [Test]
        public void SpeciesMismatchThrows()
        {
            NpcBrain brain = new NpcBrain(SpeciesId.Dragonfly, 1);
            Assert.Throws<InvalidOperationException>(() =>
                brain.Tick(0.1f, NpcFixtures.Self(SpeciesId.Moth), default(ReadOnlySpan<NearbyBugSnapshot>)));
        }

        private static void AssertCalm(SpeciesId species, NpcBehaviorState state, NpcIntent intent)
        {
            NpcDecision decision = NpcFixtures.Tick(NpcFixtures.Brain(species), NpcFixtures.Self(species), 0.1f);
            Assert.AreEqual(state, decision.State);
            Assert.AreEqual(intent, decision.Intent);
            Assert.IsFalse(decision.HasTarget);
            Assert.AreEqual(0, decision.TargetId);
            Assert.AreEqual(NpcSpeciesDecisionTuning.DefaultWanderUrgency, decision.Urgency, 1e-5f);
            NpcFixtures.AssertUnit(decision.Direction);
            Assert.AreEqual(0f, decision.Direction.Y, 1e-5f);
        }

        private static NpcDecision Hunt(float deltaTime, float distance)
        {
            return NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.Dragonfly),
                NpcFixtures.Self(SpeciesId.Dragonfly),
                deltaTime,
                NpcFixtures.Bug(2, SpeciesId.Moth, distance));
        }
    }
}
