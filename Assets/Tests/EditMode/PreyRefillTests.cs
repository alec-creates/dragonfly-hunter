using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class PreyRefillTests
    {
        private static readonly Rect Marsh = new Rect(-34f, -104f, 68f, 208f);

        [Test, Category("Smoke")]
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
                    Assert.IsTrue(PreyRefill.Counts(p, PreyRefill.StretchAhead(hunter, heading, Marsh)), "fills the stretch it was put in");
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

        [TestCase(11)]
        [TestCase(2024)]
        [TestCase(98765)]
        public void ASpotInsideANeighbouringObstacleIsRefused(int seed)
        {
            MarshLayout layout = MarshGenerator.Generate(seed, new MarshGenTuning());
            foreach (MarshObstacle obstacle in layout.Obstacles)
                Assert.IsTrue(MarshHotspots.InsideObstacle(layout, obstacle.Position));
            var perches = new List<MarshSpawnZone>();
            MarshHotspots.CollectPerches(layout, perches);
            foreach (MarshSpawnZone perch in perches)
            {
                int clear = 0;
                for (int i = 0; i < 16; i++)
                {
                    if (!MarshHotspots.InsideObstacle(layout, MarshHotspots.PointBeside(perch, i / 16f, 0.5f, layout.PlayableBounds))) clear++;
                }
                Assert.Greater(clear, 0, "every perch keeps a clear side");
            }
        }

        [TestCase(20f, 80f, 0f)]
        [TestCase(34f, 80f, 5f)]
        public void AnNpcsHomeStaysAtItsHotspot(float x, float z, float shift)
        {
            const float Inset = MarshHotspots.NpcHomeInset;
            var spot = new Vector2(x, z);
            MarshLayoutQueries.NpcArea(new MarshSpawnZone(spot, MarshHotspots.SpawnRadius), new Vector3(Inset, 3f, Inset), Marsh, out Vector2 home, out _);
            Assert.AreEqual(shift, Vector2.Distance(spot, home), 1e-3f);
        }

        [Test]
        public void AFlyAreaWithoutAHotspotIsStillStockedForItsPlayers()
        {
            var spots = new List<Vector2>();
            var inArea = new List<Vector2>();
            var half = new Vector3(32f, 3f, 25f);
            int empty = 0;
            for (int seed = 1; seed <= 60; seed++)
            {
                MarshHotspots.Collect(MarshGenerator.Generate(seed, new MarshGenTuning()), spots);
                foreach (float z in new[] { -65f, -10f, 45f })
                {
                    MarshHotspots.InArea(spots, new Vector3(0f, 4f, z), half, inArea);
                    if (inArea.Count == 0) empty++;
                    Assert.IsTrue(PreySupply.Scales(spots.Count, false), "seed " + seed + ", area " + z);
                }
            }
            Assert.Greater(empty, 0, "the seeds must include an area without a hotspot");
            Assert.IsFalse(PreySupply.Scales(spots.Count, true), "rare prey stays rare");
            Assert.IsFalse(PreySupply.Scales(0, false), "a hand-built scene keeps its own count");
        }
    }
}
