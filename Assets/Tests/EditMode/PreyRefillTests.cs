using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class PreyRefillTests
    {
        private static readonly Rect Marsh = new Rect(-34f, -104f, 68f, 208f);

        [Test]
        public void NothingAppearsInAPlayersViewUpClose()
        {
            Vector3 viewer = Vector3.zero;
            Vector3 forward = Vector3.forward;
            Assert.IsFalse(SpawnSight.IsHidden(new Vector3(0f, 0f, 20f), viewer, forward, 8f), "ahead");
            Assert.IsFalse(SpawnSight.IsHidden(new Vector3(15f, 0f, 10f), viewer, forward, 8f), "off to the side but in view");
            Assert.IsTrue(SpawnSight.IsHidden(new Vector3(0f, 0f, -20f), viewer, forward, 8f), "behind");
            Assert.IsFalse(SpawnSight.IsHidden(new Vector3(0f, 0f, -5f), viewer, forward, 8f), "behind but on top of them");
            Assert.IsTrue(SpawnSight.IsHidden(new Vector3(0f, 0f, 30.5f), viewer, forward, 8f), "a speck ahead");
        }

        [Test]
        public void ARefillLandsAheadBeyondSightAndInsideTheMarsh()
        {
            var hunter = new Vector2(0f, -20f);
            var heading = new Vector2(0.3f, 1f);
            int placed = 0;
            for (int i = 0; i <= 10; i++)
            {
                for (int j = 0; j <= 10; j++)
                {
                    if (!PreyRefill.TryPoint(hunter, heading, Marsh, i / 10f, j / 10f, out Vector2 p)) continue;
                    placed++;
                    Assert.IsTrue(Marsh.Contains(p));
                    Assert.Greater(Vector2.Dot((p - hunter).normalized, heading.normalized), 0.75f, "ahead");
                    Assert.Greater(Vector2.Distance(p, hunter), SpawnSight.ClearDistance - 0.01f);
                }
            }
            Assert.Greater(placed, 60);
            Assert.IsFalse(PreyRefill.TryPoint(hunter, Vector2.zero, Marsh, 0.5f, 0.5f, out _), "no heading, no spot");
        }

        [Test]
        public void TheStretchAheadStaysInsideTheMarshAtItsEdge()
        {
            Vector2 stretch = PreyRefill.StretchAhead(new Vector2(0f, 100f), Vector2.up, Marsh);
            Assert.AreEqual(Marsh.yMax, stretch.y, 1e-4f);
            Assert.IsTrue(PreyRefill.Counts(new Vector2(0f, 90f), stretch));
            Assert.IsFalse(PreyRefill.Counts(new Vector2(0f, 80f), stretch));
        }

        [TestCase(11)]
        [TestCase(2024)]
        [TestCase(98765)]
        public void AmbushersWaitBesideAPerchNotInsideIt(int seed)
        {
            MarshLayout layout = MarshGenerator.Generate(seed, new MarshGenTuning());
            var perches = new List<MarshSpawnZone>();
            MarshHotspots.CollectPerches(layout, perches);
            Assert.AreEqual(layout.Obstacles.Count + layout.ReedBeds.Count, perches.Count);
            var open = new Rect(-1000f, -1000f, 2000f, 2000f);
            foreach (MarshSpawnZone perch in perches)
            {
                for (int i = 0; i < 8; i++)
                {
                    float gap = Vector2.Distance(MarshHotspots.PointBeside(perch, i / 8f, i / 7f, open), perch.Center) - perch.Radius;
                    Assert.That(gap, Is.InRange(0.49f, 2.01f));
                    Assert.IsTrue(layout.PlayableBounds.Contains(MarshHotspots.PointBeside(perch, i / 8f, i / 7f, layout.PlayableBounds)));
                }
            }
        }

        [Test]
        public void AnNpcsHomeStaysAtItsHotspot()
        {
            const float Half = MarshHotspots.NpcRoamHalfSize;
            var spot = new Vector2(20f, 80f);
            MarshLayoutQueries.NpcArea(new MarshSpawnZone(spot, MarshHotspots.SpawnRadius), new Vector3(Half, 3f, Half), Marsh, out Vector2 home, out _);
            Assert.AreEqual(spot, home);
        }
    }
}
