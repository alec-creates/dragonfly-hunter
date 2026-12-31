using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class NpcRoamTests
    {
        private const float Dt = 1f / 60f;
        // A rival dragonfly: 5 m/s patrol, 1.6 chase scale, steering 4.
        private const float ChaseSpeed = 8f;
        private const float Steering = 4f;
        private static readonly Rect Marsh = Rect.MinMaxRect(-37f, -107f, 37f, 107f);

        [Test]
        public void AStarvingRivalChasesPastItsPatrolBoxWithoutTurningBackAtAWall()
        {
            NpcAiBrain brain = NpcAiFixtures.Brain(NpcBugKind.Dragonfly, new NpcPlanePoint(0f, 0f), 3);
            float leash = brain.Tuning.HuntLeash(1f);
            Vector2 position = Vector2.zero, velocity = Vector2.zero;
            var prey = new Vector2(6f, 0f);
            float farthest = 0f;
            int reversals = 0;
            bool wentHome = false;
            for (float now = 0f; now < 20f; now += Dt)
            {
                prey.x += 7f * Dt;
                NpcAiDecision d = NpcAiFixtures.Tick(brain, NpcAiFixtures.Self(x: position.x, z: position.y, hunger: 1f), Dt,
                    NpcAiFixtures.Contact(2, NpcBugKind.Fly, prey.x, prey.y));
                if (d.State == NpcAiState.Return) wentHome = true;
                Vector2 wanted = NpcRoam.InBounds(position, new Vector2(d.Direction.X, d.Direction.Z) * ChaseSpeed, Marsh);
                float before = velocity.x;
                velocity = Vector2.Lerp(velocity, wanted, 1f - Mathf.Exp(-Steering * Dt));
                if (!wentHome && before > 0.1f && velocity.x < -0.1f) reversals++;
                if (!wentHome) Assert.GreaterOrEqual(velocity.x, -0.01f, "at " + position.x);
                position += velocity * Dt;
                farthest = Mathf.Max(farthest, position.x);
            }
            Assert.AreEqual(0, reversals);
            Assert.Greater(farthest, 12f, "past the old box");
            Assert.LessOrEqual(farthest, leash + 3f);
            Assert.IsTrue(wentHome);
            Assert.Less(position.magnitude, brain.Tuning.TerritoryRadius + 1f, "back home");
        }

        [Test, Category("Smoke")]
        public void ChasingAPlayerPastTheGlassSlidesAlongItAndNeverShakes()
        {
            var position = new Vector2(30f, 0f);
            Vector2 velocity = Vector2.zero;
            for (float now = 0f; now < 6f; now += Dt)
            {
                var target = new Vector2(45f, 5f + now * 6f);
                Vector2 wanted = NpcRoam.InBounds(position, (target - position).normalized * ChaseSpeed, Marsh);
                velocity = Vector2.Lerp(velocity, wanted, 1f - Mathf.Exp(-Steering * Dt));
                position += velocity * Dt;
                Assert.GreaterOrEqual(velocity.x, -0.01f, "never thrown back");
                Assert.LessOrEqual(position.x, Marsh.xMax + 0.5f);
            }
            Assert.Greater(position.x, Marsh.xMax - 1f);
            Assert.Greater(position.y, 15f, "still following along the glass");
        }

        [Test]
        public void AGrudgeReachesAPlayerJustOutsideTheBoxAndStopsAtTheLeash()
        {
            Vector2 position = Vector2.zero, velocity = Vector2.zero;
            bool reached = false;
            for (float now = 0f; now < 8f; now += Dt)
            {
                var player = new Vector2(Mathf.Min(14f, 10f + now * 4f) + Mathf.Max(0f, now - 3f) * 7f, 0f);
                Vector2 wanted = NpcRoam.OnLeash(position, (player - position).normalized * ChaseSpeed, Vector2.zero, 20f);
                velocity = Vector2.Lerp(velocity, wanted, 1f - Mathf.Exp(-Steering * Dt));
                position += velocity * Dt;
                reached |= now < 3f && Vector2.Distance(position, player) < 1.5f;
                // By now it has turned after the player again, who flew on past it.
                if (now > 4f) Assert.GreaterOrEqual(velocity.x, -0.01f, "no turning back at the leash");
                Assert.LessOrEqual(position.x, 20.5f);
            }
            Assert.IsTrue(reached);
            Assert.Greater(position.x, 19f);
        }

        [Test]
        public void AWalkerStopsAtTheShoreOfAPondAndCanLeaveIt()
        {
            MarshLayout layout = MarshGenerator.Generate(7, new MarshGenTuning());
            foreach (MarshPond pond in layout.Ponds)
            {
                Vector2 start = pond.Center + Vector2.right * (pond.OuterRadius + 1f);
                if (MarshLayoutQueries.InWater(layout, start)) continue;
                Vector2 position = start, wanted = Vector2.right;
                for (float now = 0f; now < 60f && wanted != Vector2.zero; now += Dt)
                {
                    wanted = NpcRoam.OnLand(layout, position, (pond.Center - position).normalized * 1.5f);
                    position += wanted * Dt;
                    Assert.IsFalse(MarshLayoutQueries.InWater(layout, position), "walked into the water");
                }
                Assert.AreEqual(Vector2.zero, wanted, "waits at the shore");
                Vector2 away = (position - pond.Center).normalized * 1.5f;
                Assert.AreNotEqual(Vector2.zero, NpcRoam.OnLand(layout, position, away));
            }
        }

        [Test]
        public void HeadingBackInIsNeverHeldUp()
        {
            var home = new Vector2(-8f, 0f);
            Assert.AreEqual(home, NpcRoam.OnLeash(new Vector2(25f, 0f), home, Vector2.zero, 20f));
            Assert.AreEqual(home, NpcRoam.InBounds(new Vector2(40f, 0f), home, Marsh));
        }
    }
}
