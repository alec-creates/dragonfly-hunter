using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class MarshLayoutQueriesTests
    {
        private static readonly int[] Seeds = { 0, 7, 42, 1337, -1, 20261216 };

        private static MarshLayout Generate(int seed) => MarshGenerator.Generate(seed, new MarshGenTuning());

        [Test]
        public void WaterSitsUnderEveryShorelinePointAndAboveThePondBed()
        {
            foreach (int seed in Seeds)
            {
                MarshLayout layout = Generate(seed);
                foreach (MarshPond pond in layout.Ponds)
                {
                    float level = MarshLayoutQueries.WaterLevel(layout, pond);
                    Assert.Greater(level, MarshLayoutQueries.GroundAt(layout, pond.Center), "seed " + seed);
                    foreach (Vector2 p in pond.Outline)
                        Assert.LessOrEqual(level, MarshLayoutQueries.GroundAt(layout, p) + 1e-4f, "seed " + seed);
                }
            }
        }

        [Test]
        public void TheGoalPondIsTheNorthernmost()
        {
            foreach (int seed in Seeds)
            {
                MarshLayout layout = Generate(seed);
                int goal = MarshLayoutQueries.GoalPondIndex(layout);
                Assert.GreaterOrEqual(goal, 0);
                foreach (MarshPond pond in layout.Ponds) Assert.LessOrEqual(pond.Center.y, layout.Ponds[goal].Center.y);
            }
        }

        [Test]
        public void FoodItemsMatchThePatchCountStayInsideAndRepeatForTheSameSeed()
        {
            foreach (int seed in Seeds)
            {
                MarshLayout layout = Generate(seed);
                MarshLayout again = Generate(seed);
                var a = new List<Vector2>();
                var b = new List<Vector2>();
                for (int i = 0; i < layout.FoodPatches.Count; i++)
                {
                    MarshFoodPatch patch = layout.FoodPatches[i];
                    MarshLayoutQueries.FoodItems(layout, i, a);
                    MarshLayoutQueries.FoodItems(again, i, b);
                    Assert.AreEqual(patch.Count, a.Count);
                    CollectionAssert.AreEqual(a, b, "seed " + seed + " patch " + i);
                    foreach (Vector2 p in a) Assert.LessOrEqual((p - patch.Center).magnitude, patch.Radius + 1e-4f);
                    Assert.AreEqual(MarshLayoutQueries.ItemVariation(layout, i, 0), MarshLayoutQueries.ItemVariation(again, i, 0));
                }
            }
        }

        [Test]
        public void FoodItemsInOnePatchDoNotPileUp()
        {
            MarshLayout layout = Generate(42);
            var points = new List<Vector2>();
            for (int i = 0; i < layout.FoodPatches.Count; i++)
            {
                MarshLayoutQueries.FoodItems(layout, i, points);
                for (int x = 0; x < points.Count; x++)
                    for (int y = x + 1; y < points.Count; y++)
                        Assert.Greater((points[x] - points[y]).magnitude, 0.2f);
            }
        }

        [Test]
        public void TheRareBloomIsInANectarPatch()
        {
            foreach (int seed in Seeds)
            {
                MarshLayout layout = Generate(seed);
                int rare = MarshLayoutQueries.RareBloomPatch(layout);
                Assert.GreaterOrEqual(rare, 0);
                Assert.AreEqual(FoodKind.Nectar, layout.FoodPatches[rare].Kind);
            }
        }

        [Test]
        public void TheRichestPatchHoldsAtLeastAsMuchFoodAsAnyOther()
        {
            var reach = new Vector2(10f, 14f);
            foreach (int seed in Seeds)
            {
                MarshLayout layout = Generate(seed);
                int best = MarshLayoutQueries.RichestPatch(layout, FoodKind.Leaf, reach);
                Assert.GreaterOrEqual(best, 0);
                Assert.AreEqual(FoodKind.Leaf, layout.FoodPatches[best].Kind);
                int bestFood = FoodWithin(layout, best, reach);
                for (int i = 0; i < layout.FoodPatches.Count; i++)
                    if (layout.FoodPatches[i].Kind == FoodKind.Leaf) Assert.LessOrEqual(FoodWithin(layout, i, reach), bestFood);
            }
        }

        private static int FoodWithin(MarshLayout layout, int index, Vector2 reach)
        {
            int total = 0;
            foreach (MarshFoodPatch other in layout.FoodPatches)
            {
                if (other.Kind != FoodKind.Leaf) continue;
                Vector2 d = other.Center - layout.FoodPatches[index].Center;
                if (Mathf.Abs(d.x) <= reach.x && Mathf.Abs(d.y) <= reach.y) total += other.Count;
            }
            return total;
        }

        [Test]
        public void TheLargestReedBedIsTheWidest()
        {
            MarshLayout layout = Generate(7);
            int best = MarshLayoutQueries.LargestReedBed(layout);
            Assert.GreaterOrEqual(best, 0);
            foreach (MarshReedBed bed in layout.ReedBeds) Assert.LessOrEqual(bed.Radius, layout.ReedBeds[best].Radius);
        }

        [Test]
        public void PlayerStartsWrapAndStandAboveTheGround()
        {
            MarshLayout layout = Generate(1337);
            int count = layout.PlayerSpawns.Count;
            Assert.Greater(count, 0);
            Assert.AreEqual(MarshLayoutQueries.PlayerStart(layout, 0, 3f), MarshLayoutQueries.PlayerStart(layout, (ulong)count, 3f));
            Vector3 start = MarshLayoutQueries.PlayerStart(layout, 1, 3f);
            Assert.AreEqual(MarshLayoutQueries.GroundAt(layout, new Vector2(start.x, start.z)) + 3f, start.y, 1e-4f);
        }

        [Test]
        public void AnAdultComingUpFromUnderTheMarshStartsOnTheNearestPlayerStart()
        {
            MarshLayout layout = Generate(42);
            var nymph = new Vector3(-11f, -17f, -95f);
            var above = new Vector3(-11f, 3f, -95f);
            Vector3 start = MarshLayoutQueries.SafeAdultStart(layout, nymph, above, 3f);
            Vector3 nearest = MarshLayoutQueries.NearestPlayerStart(layout, new Vector2(above.x, above.z), 3f);
            Assert.AreEqual(nearest, start);
            Assert.IsFalse(MarshLayoutQueries.NearHazard(layout, new Vector2(start.x, start.z), MarshLayoutQueries.HazardKeepOff));
        }

        [Test]
        public void AnAdultNextToAHazardMovesToAPlayerStart()
        {
            foreach (int seed in Seeds)
            {
                MarshLayout layout = Generate(seed);
                if (layout.Hazards.Count == 0) continue;
                Vector2 plant = layout.Hazards[0].Position;
                var wanted = new Vector3(plant.x + 0.5f, 3f, plant.y);
                Vector3 start = MarshLayoutQueries.SafeAdultStart(layout, wanted, wanted, 3f);
                Assert.IsFalse(MarshLayoutQueries.NearHazard(layout, new Vector2(start.x, start.z), MarshLayoutQueries.HazardKeepOff),
                    "seed " + seed);
            }
        }

        [Test]
        public void ASafeSpotInTheAirIsKeptAndLiftedClearOfTheGround()
        {
            MarshLayout layout = Generate(42);
            MarshPlayerSpawn spawn = layout.PlayerSpawns[0];
            var wanted = new Vector3(spawn.Position.x, -0.5f, spawn.Position.y);
            var larva = new Vector3(spawn.Position.x, MarshLayoutQueries.GroundAt(layout, spawn.Position) + 0.15f, spawn.Position.y);
            Vector3 start = MarshLayoutQueries.SafeAdultStart(layout, larva, wanted, 3f);
            Assert.AreEqual(wanted.x, start.x, 1e-4f);
            Assert.AreEqual(wanted.z, start.z, 1e-4f);
            Assert.GreaterOrEqual(start.y, MarshLayoutQueries.GroundAt(layout, spawn.Position) + 1f - 1e-4f);
        }

        [Test]
        public void ZonePointsStayInTheZone()
        {
            var zone = new MarshSpawnZone(new Vector2(4f, -9f), 6f);
            for (int i = 0; i < 50; i++)
            {
                Vector2 p = MarshLayoutQueries.PointInZone(zone, i / 50f, (i * 7 % 50) / 50f);
                Assert.LessOrEqual((p - zone.Center).magnitude, zone.Radius + 1e-4f);
            }
        }

        [Test]
        public void NpcAreasStayInsideThePlayableMarsh()
        {
            foreach (int seed in Seeds)
            {
                MarshLayout layout = Generate(seed);
                Rect playable = layout.PlayableBounds;
                foreach (MarshSpawnZone zone in layout.NpcSpawnZones)
                {
                    foreach (Vector3 half in new[] { new Vector3(34f, 3f, 85f), new Vector3(11f, 1.5f, 15f), new Vector3(200f, 1f, 400f) })
                    {
                        MarshLayoutQueries.NpcArea(zone, half, playable, out Vector2 centre, out Vector3 area);
                        Assert.GreaterOrEqual(centre.x - area.x, playable.xMin - 1e-3f);
                        Assert.LessOrEqual(centre.x + area.x, playable.xMax + 1e-3f);
                        Assert.GreaterOrEqual(centre.y - area.z, playable.yMin - 1e-3f);
                        Assert.LessOrEqual(centre.y + area.z, playable.yMax + 1e-3f);
                        Assert.AreEqual(half.y, area.y);
                    }
                }
            }
        }

        [Test]
        public void ASmallNpcAreaIsCentredOnItsZone()
        {
            MarshLayout layout = Generate(42);
            MarshSpawnZone zone = layout.NpcSpawnZones[0];
            MarshLayoutQueries.NpcArea(zone, new Vector3(2f, 1f, 2f), layout.PlayableBounds, out Vector2 centre, out _);
            Assert.AreEqual(zone.Center, centre);
        }
    }
}
