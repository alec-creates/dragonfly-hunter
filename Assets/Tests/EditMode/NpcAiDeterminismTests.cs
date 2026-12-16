using System;
using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class NpcAiDeterminismTests
    {
        private const int Ticks = 200;

        [Test]
        public void SameSeedAndSameInputsGiveIdenticalDecisions()
        {
            List<NpcAiDecision> first = RunScript(seed: 7);
            List<NpcAiDecision> second = RunScript(seed: 7);

            Assert.AreEqual(Ticks, first.Count);
            Assert.AreEqual(first.Count, second.Count);
            for (int i = 0; i < first.Count; i++)
                NpcAiFixtures.AssertSameDecision(first[i], second[i]);
        }

        [Test]
        public void TheScriptExercisesMoreThanOneState()
        {
            // Guards the test above against passing because nothing ever happened.
            HashSet<NpcAiState> seen = new HashSet<NpcAiState>();
            foreach (NpcAiDecision decision in RunScript(seed: 7)) seen.Add(decision.State);

            Assert.GreaterOrEqual(seen.Count, 2);
            Assert.IsTrue(seen.Contains(NpcAiState.Hunt));
        }

        [Test]
        public void ContactOrderDoesNotChangeTheDecision()
        {
            NpcAiContact[] forward =
            {
                NpcAiFixtures.Contact(2, NpcBugKind.Fly, 5f, 1f),
                NpcAiFixtures.Contact(3, NpcBugKind.Moth, -4f, 2f),
                NpcAiFixtures.Contact(4, NpcBugKind.Dragonfly, 3f, -3f),
                NpcAiFixtures.Contact(5, NpcBugKind.Fly, 0f, 6f),
            };
            NpcAiContact[] reversed = { forward[3], forward[2], forward[1], forward[0] };
            NpcAiSelf self = NpcAiFixtures.Self(hunger: 1f);

            NpcAiBrain a = NpcAiFixtures.Brain(NpcBugKind.Dragonfly, new NpcPlanePoint(0f, 0f), 3);
            NpcAiBrain b = NpcAiFixtures.Brain(NpcBugKind.Dragonfly, new NpcPlanePoint(0f, 0f), 3);

            for (int i = 0; i < 3; i++)
            {
                NpcAiDecision expected = a.Tick(0.1f, self, forward);
                NpcAiDecision actual = b.Tick(0.1f, self, reversed);
                NpcAiFixtures.AssertSameDecision(expected, actual);
            }
        }

        [Test]
        public void EqualDistanceTieGoesToTheLowerId()
        {
            NpcAiContact high = NpcAiFixtures.Contact(9, NpcBugKind.Fly, 3f, 0f);
            NpcAiContact low = NpcAiFixtures.Contact(4, NpcBugKind.Fly, -3f, 0f);
            NpcAiSelf self = NpcAiFixtures.Self(hunger: 1f);

            Assert.AreEqual(4, NpcAiFixtures.Tick(NpcAiFixtures.Brain(NpcAiFixtures.Tuning()), self, 0.1f, high, low).TargetId);
            Assert.AreEqual(4, NpcAiFixtures.Tick(NpcAiFixtures.Brain(NpcAiFixtures.Tuning()), self, 0.1f, low, high).TargetId);
        }

        [Test]
        public void TheNearerOfTwoThreatsIsTheFleeTarget()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning());

            NpcAiDecision decision = NpcAiFixtures.Tick(
                brain, NpcAiFixtures.Self(), 0.1f,
                NpcAiFixtures.Contact(5, NpcBugKind.PrayingMantis, 4f, 0f), NpcAiFixtures.Contact(6, NpcBugKind.PrayingMantis, 0f, 3f));

            Assert.AreEqual(6, decision.TargetId);
        }

        [Test]
        public void PatrolPointsAreIdenticalForTheSameSeedAndDifferForAnother()
        {
            NpcPlanePoint home = new NpcPlanePoint(10f, -5f);
            NpcAiBrain a = NpcAiFixtures.Brain(NpcBugKind.Dragonfly, home, 11);
            NpcAiBrain b = NpcAiFixtures.Brain(NpcBugKind.Dragonfly, home, 11);
            NpcAiBrain other = NpcAiFixtures.Brain(NpcBugKind.Dragonfly, home, 12);

            Assert.AreEqual(4, a.PatrolPointCount);
            bool anyDifferent = false;
            for (int i = 0; i < a.PatrolPointCount; i++)
            {
                Assert.AreEqual(a.GetPatrolPoint(i).X, b.GetPatrolPoint(i).X);
                Assert.AreEqual(a.GetPatrolPoint(i).Z, b.GetPatrolPoint(i).Z);
                if (Math.Abs(a.GetPatrolPoint(i).X - other.GetPatrolPoint(i).X) > 1e-3f) anyDifferent = true;
            }

            Assert.IsTrue(anyDifferent);
        }

        [Test]
        public void PatrolPointsSitEvenlyOnARingAroundHome()
        {
            NpcPlanePoint home = new NpcPlanePoint(10f, -5f);
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcBugKind.Dragonfly, home, 11);

            // Default dragonfly: ring radius 12 * 0.6 = 7.2, four points a quarter turn apart.
            // Neighbouring points are 7.2 * sqrt(2) = 10.182 m apart.
            for (int i = 0; i < 4; i++)
            {
                Assert.AreEqual(7.2f, home.DistanceTo(brain.GetPatrolPoint(i)), 1e-3f);
                Assert.AreEqual(10.182f, brain.GetPatrolPoint(i).DistanceTo(brain.GetPatrolPoint((i + 1) % 4)), 1e-2f);
            }
        }

        [Test]
        public void PatrolPointIndexIsBoundsChecked()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcBugKind.Dragonfly, new NpcPlanePoint(0f, 0f), 1);

            Assert.Throws<ArgumentOutOfRangeException>(() => brain.GetPatrolPoint(-1));
            Assert.Throws<ArgumentOutOfRangeException>(() => brain.GetPatrolPoint(4));
        }

        [Test]
        public void ClaimTerritoryRebuildsPatrolAroundTheNewHome()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning(), phase: 0f, idleRoll: 0.5f);
            NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(x: 4.5f), 0.5f);
            Assert.AreEqual(NpcAiState.Idle, brain.State);

            NpcPlanePoint newHome = new NpcPlanePoint(100f, 50f);
            brain.ClaimTerritory(newHome);

            Assert.AreEqual(100f, brain.Home.X);
            Assert.AreEqual(50f, brain.Home.Z);
            Assert.AreEqual(NpcAiState.Patrol, brain.State);
            Assert.IsFalse(brain.HasTarget);
            // The scripted RNG now returns 0.5 for the phase: angle pi, so point 0 is (100 - 5, 50) and point 1 is (105, 50).
            // Ring radius is territory 10 * fraction 0.5 = 5.
            Assert.AreEqual(95f, brain.GetPatrolPoint(0).X, 1e-3f);
            Assert.AreEqual(50f, brain.GetPatrolPoint(0).Z, 1e-3f);
            Assert.AreEqual(105f, brain.GetPatrolPoint(1).X, 1e-3f);
            for (int i = 0; i < brain.PatrolPointCount; i++)
                Assert.AreEqual(5f, newHome.DistanceTo(brain.GetPatrolPoint(i)), 1e-3f);
        }

        [Test]
        public void RandomIsDrawnOnlyForPatrolPointsAndIdleEntries()
        {
            NpcAiFixtures.ScriptedRandom random = new NpcAiFixtures.ScriptedRandom(0f, 0.5f);
            NpcAiBrain brain = new NpcAiBrain(NpcAiFixtures.Tuning(), new NpcPlanePoint(0f, 0f), random);
            // One draw for the patrol phase.
            Assert.AreEqual(1, random.Draws);

            // Patrolling, sensing, fleeing and hunting draw nothing.
            NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(x: -3f), 0.1f);
            NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(x: -3f, hunger: 1f), 0.1f, NpcAiFixtures.Contact(2, NpcBugKind.Fly, -4f, 0f));
            NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(x: -3f), 0.1f, NpcAiFixtures.Contact(3, NpcBugKind.PrayingMantis, 0f, 2f));
            Assert.AreEqual(1, random.Draws);

            // Entering Idle at a patrol point draws exactly once. With phase 0, point 0 is (5, 0) and self at (4.5, 0) is 0.5 away.
            NpcAiFixtures.ScriptedRandom fresh = new NpcAiFixtures.ScriptedRandom(0f, 0.5f);
            NpcAiBrain second = new NpcAiBrain(NpcAiFixtures.Tuning(), new NpcPlanePoint(0f, 0f), fresh);
            NpcAiFixtures.Tick(second, NpcAiFixtures.Self(x: 4.5f), 0.1f);
            Assert.AreEqual(2, fresh.Draws);
        }

        [Test]
        public void MantisWithNoPatrolSpendsNoRandom()
        {
            NpcAiFixtures.ScriptedRandom random = new NpcAiFixtures.ScriptedRandom(0.5f);

            new NpcAiBrain(NpcAiTuning.CreateDefault(NpcBugKind.PrayingMantis), new NpcPlanePoint(0f, 0f), random);

            Assert.AreEqual(0, random.Draws);
        }

        private static List<NpcAiDecision> RunScript(int seed)
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcBugKind.Dragonfly, new NpcPlanePoint(0f, 0f), seed);
            List<NpcAiDecision> decisions = new List<NpcAiDecision>(Ticks);
            float x = 0f;
            float z = 0f;

            for (int i = 0; i < Ticks; i++)
            {
                float t = i * 0.1f;
                // Moving bugs on fixed paths; a mantis sweeps across the territory and the hunger swings between sated and starving.
                NpcAiContact[] contacts =
                {
                    NpcAiFixtures.Contact(2, NpcBugKind.Fly, 8f * MathF.Cos(t), 8f * MathF.Sin(t)),
                    NpcAiFixtures.Contact(3, NpcBugKind.Moth, 6f * MathF.Sin(0.7f * t), -6f * MathF.Cos(0.7f * t)),
                    NpcAiFixtures.Contact(4, NpcBugKind.PrayingMantis, 24f - 2.4f * t, 3f),
                    NpcAiFixtures.Contact(5, NpcBugKind.Dragonfly, 14f * MathF.Cos(0.3f * t + 1f), 14f * MathF.Sin(0.3f * t + 1f)),
                };
                float hunger = 0.5f + 0.5f * MathF.Sin(0.2f * t);
                NpcAiSelf self = NpcAiFixtures.Self(x: x, z: z, hunger: hunger);

                NpcAiDecision decision = brain.Tick(0.1f, self, contacts);
                decisions.Add(decision);

                // The body follows the decision, so later ticks depend on earlier ones.
                x += decision.Direction.X * decision.Urgency * 0.5f;
                z += decision.Direction.Z * decision.Urgency * 0.5f;
            }

            return decisions;
        }
    }
}
