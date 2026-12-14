using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class NpcTargetSelectionTests
    {
        [Test]
        public void DragonflyHuntsMothsAndNotItsOwnSpeciesOrAMantis()
        {
            NpcDecision moth = See(NpcFixtures.Bug(2, SpeciesId.Moth, 4f));
            NpcDecision kin = See(NpcFixtures.Bug(2, SpeciesId.Dragonfly, 1f));
            NpcDecision mantis = See(NpcFixtures.Bug(4, SpeciesId.PrayingMantis, 4f));

            Assert.AreEqual(NpcBehaviorState.Hunt, moth.State);
            Assert.AreEqual(2, moth.TargetId);
            Assert.AreEqual(NpcBehaviorState.Wander, kin.State);
            Assert.IsFalse(kin.HasTarget);
            Assert.AreEqual(NpcBehaviorState.Flee, mantis.State);
        }

        [Test]
        public void SkipsDeadNanInfiniteAndUnknownRows()
        {
            NpcDecision decision = See(
                NpcFixtures.Bug(2, SpeciesId.Moth, float.NaN),
                NpcFixtures.Bug(3, SpeciesId.Moth, float.PositiveInfinity),
                NpcFixtures.Bug(4, SpeciesId.Moth, float.NegativeInfinity),
                NpcFixtures.Bug(5, SpeciesId.Moth, 2f, isAlive: false),
                NpcFixtures.Bug(6, (SpeciesId)40, 1f),
                NpcFixtures.Bug(7, SpeciesId.Moth, 4f, closingSpeed: float.NaN));

            Assert.AreEqual(NpcBehaviorState.Hunt, decision.State);
            Assert.AreEqual(7, decision.TargetId);
            Assert.AreEqual(NpcIntent.Approach, decision.Intent);
        }

        [Test]
        public void NegativeDistanceIsContactAndStillUsesARealDirection()
        {
            NpcDecision decision = See(NpcFixtures.Bug(2, SpeciesId.Moth, -3f, directionX: 0f, directionY: 2f, directionZ: 0f));

            Assert.AreEqual(NpcIntent.Strike, decision.Intent);
            Assert.AreEqual(0f, decision.Direction.X, 1e-5f);
            Assert.AreEqual(1f, decision.Direction.Y, 1e-5f);
            Assert.AreEqual(0f, decision.Direction.Z, 1e-5f);
        }

        [Test]
        public void MissingDirectionFallsBackToAStableHeading()
        {
            NearbyBugSnapshot overlap = NpcFixtures.Bug(2, SpeciesId.Moth, 0f, directionX: 0f, directionY: 0f, directionZ: 0f);
            NpcDecision first = See(overlap);
            NpcDecision second = See(overlap);

            Assert.AreEqual(NpcIntent.Strike, first.Intent);
            NpcFixtures.AssertUnit(first.Direction);
            Assert.AreEqual(first.Direction.X, second.Direction.X, 1e-5f);
            Assert.AreEqual(first.Direction.Z, second.Direction.Z, 1e-5f);
        }

        [Test]
        public void NonUnitDirectionIsNormalizedAndFleeRunsTheOtherWay()
        {
            NpcDecision decision = NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.Dragonfly),
                NpcFixtures.Self(SpeciesId.Dragonfly),
                0f,
                NpcFixtures.Bug(4, SpeciesId.PrayingMantis, 3f, directionX: 4f, directionY: 0f, directionZ: 0f));

            Assert.AreEqual(NpcIntent.Flee, decision.Intent);
            Assert.AreEqual(-1f, decision.Direction.X, 1e-5f);
            Assert.AreEqual(0f, decision.Direction.Y, 1e-5f);
        }

        [Test]
        public void GarbageRowsStayFiniteAndTheNegativeMantisIsTheThreat()
        {
            NpcBrain brain = NpcFixtures.Brain(SpeciesId.Dragonfly);
            NearbyBugSnapshot[] junk =
            {
                NpcFixtures.Bug(2, SpeciesId.Moth, float.NaN),
                NpcFixtures.Bug(3, SpeciesId.Moth, float.PositiveInfinity),
                NpcFixtures.Bug(4, SpeciesId.Moth, float.NegativeInfinity),
                NpcFixtures.Bug(5, SpeciesId.PrayingMantis, -2f, closingSpeed: float.PositiveInfinity),
                NpcFixtures.Bug(6, (SpeciesId)40, 1f),
                NpcFixtures.Bug(7, SpeciesId.Moth, 1f, isAlive: false),
                NpcFixtures.Bug(1, SpeciesId.Moth, 0.2f),
            };

            for (int i = 0; i < 10; i++)
            {
                NpcDecision decision = brain.Tick(0.1f, NpcFixtures.Self(SpeciesId.Dragonfly), junk);
                Assert.IsFalse(float.IsNaN(decision.Urgency) || float.IsInfinity(decision.Urgency));
                Assert.GreaterOrEqual(decision.Urgency, 0f);
                Assert.LessOrEqual(decision.Urgency, 1f);
                Assert.IsTrue(decision.Direction.IsFinite);
                Assert.AreEqual(NpcBehaviorState.Flee, decision.State);
                Assert.AreEqual(5, decision.TargetId);
            }
        }

        [Test]
        public void SkipsSelfAndKeepsARealPrey()
        {
            NpcDecision onlySelf = See(NpcFixtures.Bug(1, SpeciesId.Moth, 0.2f));
            NpcDecision withPrey = See(
                NpcFixtures.Bug(1, SpeciesId.Moth, 0.2f),
                NpcFixtures.Bug(8, SpeciesId.Moth, 4f));

            Assert.IsFalse(onlySelf.HasTarget);
            Assert.AreEqual(NpcBehaviorState.Wander, onlySelf.State);
            Assert.AreEqual(8, withPrey.TargetId);
        }

        [Test]
        public void BugIdZeroIsARealTarget()
        {
            NpcDecision decision = See(NpcFixtures.Bug(0, SpeciesId.Moth, 4f));

            Assert.IsTrue(decision.HasTarget);
            Assert.AreEqual(0, decision.TargetId);
        }

        [Test]
        public void FirstSaneRowForAnIdWinsAndADeadRowDoesNotBlockTheNext()
        {
            NpcDecision firstLive = See(
                NpcFixtures.Bug(4, SpeciesId.Moth, 2f, directionX: 1f),
                NpcFixtures.Bug(4, SpeciesId.Moth, 6f, directionX: 0f, directionZ: 1f));
            NpcDecision deadThenLive = See(
                NpcFixtures.Bug(4, SpeciesId.Moth, 2f, isAlive: false),
                NpcFixtures.Bug(4, SpeciesId.Moth, 6f, directionX: 0f, directionZ: 1f));

            Assert.AreEqual(NpcIntent.Strike, firstLive.Intent);
            Assert.AreEqual(1f, firstLive.Direction.X, 1e-5f);
            Assert.AreEqual(NpcIntent.Approach, deadThenLive.Intent);
            Assert.AreEqual(1f, deadThenLive.Direction.Z, 1e-5f);
        }

        [Test]
        public void SameNonZeroLineageIsNeitherPreyNorThreat()
        {
            NpcDecision allyPrey = NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.Dragonfly),
                NpcFixtures.Self(SpeciesId.Dragonfly, lineageId: 4),
                0f,
                NpcFixtures.Bug(2, SpeciesId.Moth, 1f, lineageId: 4));
            NpcDecision otherLineage = NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.Dragonfly),
                NpcFixtures.Self(SpeciesId.Dragonfly, lineageId: 4),
                0f,
                NpcFixtures.Bug(2, SpeciesId.Moth, 4f, lineageId: 5));
            NpcDecision unaffiliatedPrey = NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.Dragonfly),
                NpcFixtures.Self(SpeciesId.Dragonfly, lineageId: 4),
                0f,
                NpcFixtures.Bug(2, SpeciesId.Moth, 4f, lineageId: 0));
            NpcDecision allyThreat = NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.Dragonfly),
                NpcFixtures.Self(SpeciesId.Dragonfly, lineageId: 7),
                0f,
                NpcFixtures.Bug(4, SpeciesId.PrayingMantis, 1f, lineageId: 7),
                NpcFixtures.Bug(2, SpeciesId.Moth, 4f, lineageId: 8));

            Assert.AreEqual(NpcBehaviorState.Wander, allyPrey.State);
            Assert.IsFalse(allyPrey.HasTarget);
            Assert.AreEqual(2, otherLineage.TargetId);
            Assert.AreEqual(2, unaffiliatedPrey.TargetId);
            Assert.AreEqual(NpcBehaviorState.Hunt, allyThreat.State);
            Assert.AreEqual(2, allyThreat.TargetId);
        }

        [Test]
        public void LineageZeroDoesNotCountAsOneFamily()
        {
            NpcDecision decision = NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.Dragonfly),
                NpcFixtures.Self(SpeciesId.Dragonfly, lineageId: 0),
                0f,
                NpcFixtures.Bug(2, SpeciesId.Moth, 4f, lineageId: 0));

            Assert.AreEqual(NpcBehaviorState.Hunt, decision.State);
            Assert.AreEqual(2, decision.TargetId);
        }

        [Test]
        public void PlayerBiasWinsAnOtherwiseEqualMothAndDoesNotHideAMuchCloserNpc()
        {
            NpcDecision equal = See(
                NpcFixtures.Bug(2, SpeciesId.Moth, 4f, isPlayer: false),
                NpcFixtures.Bug(3, SpeciesId.Moth, 4f, isPlayer: true));
            NpcDecision closerNpc = See(
                NpcFixtures.Bug(2, SpeciesId.Moth, 1f, isPlayer: false),
                NpcFixtures.Bug(3, SpeciesId.Moth, 6f, isPlayer: true));

            Assert.AreEqual(3, equal.TargetId);
            Assert.AreEqual(2, closerNpc.TargetId);
        }

        [Test]
        public void EqualScoresWithoutBiasPreferTheLowerId()
        {
            NpcSpeciesDecisionTuning tuning = NpcFixtures.Copy(
                NpcSpeciesDecisionTuning.CreateDefault(SpeciesId.Dragonfly),
                playerHuntBias: 0f);
            NpcDecision decision = NpcFixtures.Tick(
                NpcFixtures.Brain(tuning),
                NpcFixtures.Self(SpeciesId.Dragonfly),
                0f,
                NpcFixtures.Bug(5, SpeciesId.Moth, 4f),
                NpcFixtures.Bug(2, SpeciesId.Moth, 4f));

            Assert.AreEqual(2, decision.TargetId);
        }

        [Test]
        public void RetargetWaitsForAClearlyBetterPreyUnlessTheNewOneIsInStrikeRange()
        {
            NpcBrain brain = NpcFixtures.Brain(SpeciesId.Dragonfly);
            NpcSelfState self = NpcFixtures.Self(SpeciesId.Dragonfly);
            NpcDecision locked = NpcFixtures.Tick(brain, self, 0f, NpcFixtures.Bug(2, SpeciesId.Moth, 4f));
            Assert.AreEqual(2, locked.TargetId);

            NpcDecision held = NpcFixtures.Tick(
                brain,
                self,
                0f,
                NpcFixtures.Bug(2, SpeciesId.Moth, 4f),
                NpcFixtures.Bug(3, SpeciesId.Moth, 4.2f, isPlayer: true));
            Assert.AreEqual(2, held.TargetId);

            NpcDecision switched = NpcFixtures.Tick(
                brain,
                self,
                0f,
                NpcFixtures.Bug(2, SpeciesId.Moth, 4f),
                NpcFixtures.Bug(3, SpeciesId.Moth, 1f, isPlayer: true));
            Assert.AreEqual(3, switched.TargetId);

            NpcBrain strike = NpcFixtures.Brain(SpeciesId.Dragonfly);
            NpcFixtures.Tick(strike, self, 0f, NpcFixtures.Bug(2, SpeciesId.Moth, 4f));
            NpcDecision jaw = NpcFixtures.Tick(
                strike,
                self,
                0f,
                NpcFixtures.Bug(2, SpeciesId.Moth, 4f),
                NpcFixtures.Bug(5, SpeciesId.Moth, 2.5f));
            Assert.AreEqual(5, jaw.TargetId);
            Assert.AreEqual(NpcIntent.Strike, jaw.Intent);
        }

        [Test]
        public void FleeTargetSwitchesWhenAQuieterPredatorStepsInsideTheFleeRadius()
        {
            NpcBrain brain = NpcFixtures.Brain(SpeciesId.Dragonfly);
            NpcSelfState self = NpcFixtures.Self(SpeciesId.Dragonfly);
            NpcDecision far = NpcFixtures.Tick(
                brain,
                self,
                0f,
                NpcFixtures.Bug(8, SpeciesId.PrayingMantis, 7.2f, closingSpeed: PredationRules.ClosingSpeedForFullThreat, directionX: 0f, directionZ: 1f));
            Assert.AreEqual(8, far.TargetId);

            NpcDecision face = NpcFixtures.Tick(
                brain,
                self,
                0f,
                NpcFixtures.Bug(8, SpeciesId.PrayingMantis, 7.2f, closingSpeed: PredationRules.ClosingSpeedForFullThreat, directionX: 0f, directionZ: 1f),
                NpcFixtures.Bug(9, SpeciesId.PrayingMantis, 5.9f, directionX: 1f));
            Assert.AreEqual(9, face.TargetId);
            Assert.AreEqual(-1f, face.Direction.X, 1e-5f);
        }

        [Test]
        public void AmbushReadyMantisOutranksADragonflyAtTheSameDistance()
        {
            NpcDecision decision = NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.Moth),
                NpcFixtures.Self(SpeciesId.Moth),
                0f,
                NpcFixtures.Bug(2, SpeciesId.Dragonfly, 4f, directionX: 0f, directionZ: 1f),
                NpcFixtures.Bug(3, SpeciesId.PrayingMantis, 4f, ambushReady: true, directionX: 1f));

            Assert.AreEqual(3, decision.TargetId);
            Assert.AreEqual(-1f, decision.Direction.X, 1e-5f);
            Assert.AreEqual(0.75f, decision.Urgency, 0.0001f);
        }

        [Test]
        public void TiedThreatsPreferTheLowerIdWhenNeitherIsAmbushing()
        {
            NpcDecision decision = NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.Moth),
                NpcFixtures.Self(SpeciesId.Moth),
                0f,
                NpcFixtures.Bug(3, SpeciesId.PrayingMantis, 4f),
                NpcFixtures.Bug(2, SpeciesId.Dragonfly, 4f));

            Assert.AreEqual(2, decision.TargetId);
            Assert.AreEqual(0.5f, decision.Urgency, 0.0001f);
        }

        [Test]
        public void MantisIgnoresBugsItCannotCatchAndDoesNotFleeThem()
        {
            NpcDecision decision = NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.PrayingMantis),
                NpcFixtures.Self(SpeciesId.PrayingMantis),
                0f,
                NpcFixtures.Bug(9, SpeciesId.PrayingMantis, 1f));

            Assert.AreEqual(NpcBehaviorState.Wander, decision.State);
            Assert.IsFalse(decision.HasTarget);
        }

        private static NpcDecision See(params NearbyBugSnapshot[] nearby)
        {
            return NpcFixtures.Tick(
                NpcFixtures.Brain(SpeciesId.Dragonfly),
                NpcFixtures.Self(SpeciesId.Dragonfly),
                0f,
                nearby);
        }
    }
}
