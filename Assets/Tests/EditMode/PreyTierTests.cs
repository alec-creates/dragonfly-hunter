using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class PreyTierTests
    {
        // The catch basket's radius and the longest intercept dash, from the dragonfly's prefab.
        private const float BasketRadius = 0.9f;
        private const float LongestDashSeconds = 0.8f;
        // An NPC moth flat out: 2.5 m/s patrol x 3.5 flee scale, steering 4.
        private const float MothFleeSpeed = 8.75f;
        private const float MothSteering = 4f;

        [Test]
        public void EachKindHuntsLikeItsTier()
        {
            Assert.AreEqual(PreyTier.Easy, PreyTiers.For(NpcBugKind.Fly));
            Assert.AreEqual(PreyTier.Erratic, PreyTiers.For(NpcBugKind.Moth));
            Assert.AreEqual(PreyTier.Evasive, PreyTiers.For(NpcBugKind.Dragonfly));
            Assert.AreEqual(PreyTier.None, PreyTiers.For(NpcBugKind.PrayingMantis));
        }

        [Test]
        public void JukesAlternateOnASteadyBeat()
        {
            const float Hold = JukeRhythm.HoldSeconds;
            for (int beat = 0; beat < 8; beat++)
            {
                int side = beat % 2 == 0 ? 1 : -1;
                Assert.AreEqual(side, JukeRhythm.SideAt((beat + 0.01f) * Hold), "start of beat " + beat);
                Assert.AreEqual(side, JukeRhythm.SideAt((beat + 0.99f) * Hold), "end of beat " + beat);
            }
        }

        [Test]
        public void AJukeTurnsTheCourseWithoutLosingSpeedOrGround()
        {
            var course = new NpcDirection(1f, 0f, 0f);
            NpcDirection a = JukeRhythm.Turn(course, 0f);
            NpcDirection b = JukeRhythm.Turn(course, JukeRhythm.HoldSeconds * 1.5f);
            Assert.AreEqual(1f, a.SqrMagnitude, 1e-4f);
            Assert.AreEqual(a.X, b.X, 1e-4f);
            Assert.AreEqual(-a.Z, b.Z, 1e-4f);
            Assert.Greater(a.X, 0.5f, "still gaining on where it is going");
        }

        [Test]
        public void ADashReleasedAfterAJukeCatchesAndOneReleasedAcrossItMisses()
        {
            Assert.Less(PredictionError(0.5f, 0.4f), BasketRadius, "released once it settled on its new line");
            Assert.Less(PredictionError(0.6f, LongestDashSeconds), BasketRadius, "even from the longest range, a moment later");
            Assert.Greater(PredictionError(JukeRhythm.HoldSeconds - 0.05f, 0.4f), BasketRadius * 1.5f, "released just before the next juke");
        }

        /// <summary>
        /// How far a fleeing moth ends up from the point a constant-velocity prediction gave, for a dash released
        /// <paramref name="afterJuke"/> seconds after a juke.
        /// </summary>
        private static float PredictionError(float afterJuke, float dashSeconds)
        {
            const float Dt = 0.005f;
            var course = new NpcDirection(1f, 0f, 0f);
            Vector2 velocity = Vector2.zero;
            Vector2 position = Vector2.zero;
            float release = JukeRhythm.HoldSeconds * 4f + afterJuke;
            Vector2 predicted = Vector2.zero;
            bool released = false;
            for (float clock = 0f; clock < release + dashSeconds; clock += Dt)
            {
                if (!released && clock >= release)
                {
                    released = true;
                    predicted = position + velocity * dashSeconds;
                }
                NpcDirection d = JukeRhythm.Turn(course, clock);
                velocity = Vector2.Lerp(velocity, new Vector2(d.X, d.Z) * MothFleeSpeed, 1f - Mathf.Exp(-MothSteering * Dt));
                position += velocity * Dt;
            }
            return Vector2.Distance(position, predicted);
        }

        [Test]
        public void APatrollingMothWeavesButStillReachesItsPoint()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning(kind: NpcBugKind.Moth, isTerritorial: false));
            // Phase 0: the first patrol point is at (5, 0).
            float x = 0f, z = 0f;
            bool left = false, right = false, arrived = false;
            for (int i = 0; i < 100 && !arrived; i++)
            {
                NpcAiDecision d = NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(NpcBugKind.Moth, x: x, z: z), 0.1f);
                arrived = d.State == NpcAiState.Idle;
                left |= d.Direction.Z > 0.3f;
                right |= d.Direction.Z < -0.3f;
                x += d.Direction.X * 0.2f;
                z += d.Direction.Z * 0.2f;
            }
            Assert.IsTrue(arrived, "stopped at (" + x + ", " + z + ")");
            Assert.IsTrue(left && right, "swung to both sides");
        }

        [Test]
        public void AFleeingMothJukesWhileStillGettingAway()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcAiFixtures.Tuning(kind: NpcBugKind.Moth, isTerritorial: false));
            float previous = 0f;
            int swings = 0;
            for (int i = 0; i < 40; i++)
            {
                NpcAiDecision d = NpcAiFixtures.Tick(
                    brain, NpcAiFixtures.Self(NpcBugKind.Moth), 0.1f, NpcAiFixtures.Contact(2, NpcBugKind.Dragonfly, -3f, 0f));
                Assert.AreEqual(NpcAiState.Flee, d.State);
                Assert.Greater(d.Direction.X, 0.5f, "away from the hunter");
                if (previous * d.Direction.Z < 0f) swings++;
                previous = d.Direction.Z;
            }
            Assert.That(swings, Is.InRange(2, 4), "about one juke per beat over 4 s");
        }

        [Test]
        public void TheSameSeedJukesTheSameWay()
        {
            NpcAiBrain a = NpcAiFixtures.Brain(NpcBugKind.Moth, new NpcPlanePoint(0f, 0f), 77);
            NpcAiBrain b = NpcAiFixtures.Brain(NpcBugKind.Moth, new NpcPlanePoint(0f, 0f), 77);
            for (int i = 0; i < 200; i++)
                NpcAiFixtures.AssertSameDecision(
                    NpcAiFixtures.Tick(a, NpcAiFixtures.Self(NpcBugKind.Moth), 0.05f),
                    NpcAiFixtures.Tick(b, NpcAiFixtures.Self(NpcBugKind.Moth), 0.05f));
        }

        [Test]
        public void EasyPreyFliesLongLegsThatStayInItsArea()
        {
            var centre = new Vector3(10f, 4f, -20f);
            var half = new Vector3(9f, 3f, 9f);
            var random = new SeededNpcRandom(5);
            Vector3 at = centre;
            float flown = 0f;
            for (int leg = 0; leg < 200; leg++)
            {
                Vector3 to = StraightFlight.NextPoint(at, centre, half, random.NextUnitFloat(), random.NextUnitFloat(), random.NextUnitFloat());
                Vector3 off = to - centre;
                Assert.LessOrEqual(Mathf.Abs(off.x), half.x + 1e-3f);
                Assert.LessOrEqual(Mathf.Abs(off.y), half.y + 1e-3f);
                Assert.LessOrEqual(Mathf.Abs(off.z), half.z + 1e-3f);
                float seconds = StraightFlight.LegSeconds(Vector3.Distance(at, to), 5.5f, random.NextUnitFloat());
                Assert.LessOrEqual(seconds, StraightFlight.MaxLegSeconds);
                flown += seconds;
                at += (to - at).normalized * seconds * 5.5f;
            }
            Assert.Greater(flown / 200f, LongestDashSeconds * 2f, "a dash usually fits inside one leg");
        }
    }
}
