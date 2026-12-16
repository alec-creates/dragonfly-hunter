using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class MarshGeneratorTests
    {
        private const float Tolerance = 1e-3f;

        private static readonly int[] Seeds = { 0, 1, 7, 42, 1337, -1, int.MaxValue, int.MinValue, 20261216, -987654 };

        private static MarshLayout Generate(int seed, MarshGenTuning tuning = null) =>
            MarshGenerator.Generate(seed, tuning ?? new MarshGenTuning());

        // ---------- Determinism ----------

        [Test]
        public void SameSeedGivesAnIdenticalLayout()
        {
            foreach (int seed in Seeds)
            {
                MarshLayout a = Generate(seed);
                MarshLayout b = Generate(seed);
                AssertSameLayout(a, b);
                Assert.AreEqual(a.ComputeHash(), b.ComputeHash(), "seed " + seed);
            }
        }

        [Test]
        public void SettingsAssetAndDefaultTuningGiveTheSameLayout()
        {
            var settings = ScriptableObject.CreateInstance<MarshGenSettings>();
            try
            {
                AssertSameLayout(MarshGenerator.Generate(99, settings), Generate(99));
                AssertSameLayout(MarshGenerator.Generate(99, (MarshGenSettings)null), Generate(99));
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void DifferentSeedsGiveDifferentLayouts()
        {
            var hashes = new HashSet<ulong>();
            foreach (int seed in Seeds) hashes.Add(Generate(seed).ComputeHash());
            Assert.AreEqual(Seeds.Length, hashes.Count, "Every seed should make its own marsh.");

            MarshLayout a = Generate(1);
            MarshLayout b = Generate(2);
            Assert.AreNotEqual(a.Ponds[0].Center, b.Ponds[0].Center, "Neighbouring seeds must not share pond spots.");
            Assert.AreNotEqual(a.Terrain[5, 5], b.Terrain[5, 5]);
        }

        [Test]
        public void ChangingOneDensityDoesNotMovePonds()
        {
            MarshLayout a = Generate(5);
            MarshLayout b = Generate(5, new MarshGenTuning { ReedBedDensity = 3f });
            Assert.AreEqual(a.Ponds.Count, b.Ponds.Count);
            for (int i = 0; i < a.Ponds.Count; i++) Assert.AreEqual(a.Ponds[i].Center, b.Ponds[i].Center);
        }

        // ---------- Bounds and edge margin ----------

        [Test]
        public void NothingIsPlacedOutsideThePlayableBounds()
        {
            foreach (int seed in Seeds)
            {
                MarshLayout layout = Generate(seed);
                Rect play = layout.PlayableBounds;
                string at = "seed " + seed;

                foreach (MarshPond p in layout.Ponds)
                {
                    AssertCircleInside(play, p.Center, p.OuterRadius, at + " pond");
                    foreach (Vector2 point in p.Outline)
                    {
                        Assert.LessOrEqual((point - p.Center).magnitude, p.OuterRadius + Tolerance, at + " shoreline");
                        AssertCircleInside(play, point, 0f, at + " shoreline point");
                    }
                }
                foreach (MarshReedBed r in layout.ReedBeds) AssertCircleInside(play, r.Center, r.Radius, at + " reeds");
                foreach (MarshObstacle o in layout.Obstacles) AssertCircleInside(play, o.Position, o.Radius, at + " " + o.Kind);
                foreach (MarshFoodPatch f in layout.FoodPatches) AssertCircleInside(play, f.Center, f.Radius, at + " food");
                foreach (MarshHazardSpot h in layout.Hazards) AssertCircleInside(play, h.Position, 0f, at + " " + h.Plant);
                foreach (MarshSpawnZone z in layout.NpcSpawnZones) AssertCircleInside(play, z.Center, z.Radius, at + " npc zone");
                foreach (MarshPlayerSpawn s in layout.PlayerSpawns) AssertCircleInside(play, s.Position, 0f, at + " player spawn");
            }
        }

        [Test]
        public void EdgeMarginLeavesAClearFlightStripInsideTheGlass()
        {
            var tuning = new MarshGenTuning { MapSize = new Vector2(60f, 90f), EdgeMargin = 8f };
            MarshLayout layout = Generate(3, tuning);

            Assert.AreEqual(-30f, layout.Bounds.xMin, Tolerance);
            Assert.AreEqual(45f, layout.Bounds.yMax, Tolerance);
            Assert.AreEqual(-22f, layout.PlayableBounds.xMin, Tolerance);
            Assert.AreEqual(37f, layout.PlayableBounds.yMax, Tolerance);
            Assert.AreEqual(44f, layout.PlayableBounds.width, Tolerance);
        }

        [Test]
        public void TerrainCoversTheWholeMapAndPondsSitInBasins()
        {
            MarshLayout layout = Generate(11);
            MarshHeightField terrain = layout.Terrain;
            Assert.LessOrEqual(terrain.Origin.x, layout.Bounds.xMin);
            Assert.LessOrEqual(terrain.Origin.y, layout.Bounds.yMin);
            Assert.GreaterOrEqual(terrain.Origin.x + (terrain.CountX - 1) * terrain.Spacing, layout.Bounds.xMax - Tolerance);
            Assert.GreaterOrEqual(terrain.Origin.y + (terrain.CountZ - 1) * terrain.Spacing, layout.Bounds.yMax - Tolerance);

            var tuning = new MarshGenTuning();
            foreach (MarshPond pond in layout.Ponds)
            {
                float centre = terrain.SampleHeight(pond.Center.x, pond.Center.y);
                Assert.Less(centre, -tuning.PondDepth * 0.5f, "Pond centres are dug out.");
            }
        }

        // ---------- Ponds ----------

        [Test]
        public void PondsNeverOverlapAndKeepTheirGap()
        {
            var tuning = new MarshGenTuning { PondCountMin = 6, PondCountMax = 8 };
            foreach (int seed in Seeds)
            {
                MarshLayout layout = Generate(seed, tuning);
                Assert.GreaterOrEqual(layout.Ponds.Count, 1, "seed " + seed);
                for (int i = 0; i < layout.Ponds.Count; i++)
                {
                    for (int j = i + 1; j < layout.Ponds.Count; j++)
                    {
                        MarshPond a = layout.Ponds[i];
                        MarshPond b = layout.Ponds[j];
                        float distance = (a.Center - b.Center).magnitude;
                        Assert.GreaterOrEqual(distance + Tolerance, a.OuterRadius + b.OuterRadius + tuning.PondGap,
                            "seed " + seed + " ponds " + i + "/" + j);
                    }
                }
            }
        }

        [Test]
        public void PondCountStaysInsideTheRangeAndShapesAreIrregular()
        {
            var tuning = new MarshGenTuning();
            foreach (int seed in Seeds)
            {
                MarshLayout layout = Generate(seed);
                Assert.That(layout.Ponds.Count, Is.InRange(tuning.PondCountMin, tuning.PondCountMax), "seed " + seed);
                foreach (MarshPond p in layout.Ponds)
                {
                    Assert.AreEqual(tuning.PondShapePoints, p.Outline.Count);
                    Assert.That(p.Radius, Is.InRange(tuning.PondRadiusMin, tuning.PondRadiusMax));
                    float nearest = float.MaxValue, farthest = 0f;
                    foreach (Vector2 point in p.Outline)
                    {
                        float d = (point - p.Center).magnitude;
                        nearest = Mathf.Min(nearest, d);
                        farthest = Mathf.Max(farthest, d);
                    }
                    Assert.Greater(farthest - nearest, 0.01f, "A pond should not be a perfect circle.");
                }
            }
        }

        // ---------- Spawns ----------

        [Test]
        public void PlayerSpawnsAreSafeFromHazardsPondsAndEachOther()
        {
            var tuning = new MarshGenTuning { HazardFrequency = 3f };
            foreach (int seed in Seeds)
            {
                MarshLayout layout = Generate(seed, tuning);
                string at = "seed " + seed;
                Assert.AreEqual(tuning.PlayerSpawnCount, layout.PlayerSpawns.Count, at);

                for (int i = 0; i < layout.PlayerSpawns.Count; i++)
                {
                    Vector2 s = layout.PlayerSpawns[i].Position;
                    for (int j = i + 1; j < layout.PlayerSpawns.Count; j++)
                        Assert.GreaterOrEqual((s - layout.PlayerSpawns[j].Position).magnitude + Tolerance, tuning.SpawnSafetyRadius, at + " spawn pair");
                    foreach (MarshHazardSpot h in layout.Hazards)
                        Assert.GreaterOrEqual((s - h.Position).magnitude + Tolerance, tuning.SpawnSafetyRadius, at + " " + h.Plant);
                    foreach (MarshPond p in layout.Ponds)
                        Assert.Greater((s - p.Center).magnitude, p.OuterRadius, at + " spawn in a pond");
                    foreach (MarshObstacle o in layout.Obstacles)
                        Assert.Greater((s - o.Position).magnitude, o.Radius, at + " spawn inside a " + o.Kind);
                    foreach (MarshSpawnZone z in layout.NpcSpawnZones)
                        Assert.Greater((s - z.Center).magnitude, z.Radius, at + " spawn inside an NPC zone");
                }
            }
        }

        [Test]
        public void PlayerSpawnsFaceTheMapCentre()
        {
            foreach (MarshPlayerSpawn s in Generate(8).PlayerSpawns)
            {
                float radians = s.Yaw * Mathf.Deg2Rad;
                var facing = new Vector2(Mathf.Sin(radians), Mathf.Cos(radians));
                Assert.Greater(Vector2.Dot(facing, -s.Position.normalized), 0.99f);
            }
        }

        [Test]
        public void NpcZonesAreCreatedOnLand()
        {
            var tuning = new MarshGenTuning();
            MarshLayout layout = Generate(21);
            Assert.AreEqual(tuning.NpcSpawnZoneCount, layout.NpcSpawnZones.Count);
            foreach (MarshSpawnZone z in layout.NpcSpawnZones)
                foreach (MarshPond p in layout.Ponds)
                    Assert.Greater((z.Center - p.Center).magnitude, p.OuterRadius);
        }

        // ---------- Hazards ----------

        [Test]
        public void HazardCountsFollowFrequencyAndWeights()
        {
            // 100 x 100 map, 5 m margin: 90 x 90 = 8100 m². 2 per 1000 m² = 16.2, so 16 plants, split 1:1:0:2.
            var tuning = new MarshGenTuning
            {
                MapSize = new Vector2(100f, 100f),
                EdgeMargin = 5f,
                HazardFrequency = 2f,
                ThornbushWeight = 1f,
                SundewWeight = 1f,
                SnapTrapWeight = 0f,
                BroadFernWeight = 2f,
                PlayerSpawnCount = 4,
            };
            CollectionAssert.AreEqual(new[] { 4, 4, 0, 8 }, MarshGenerator.PlanHazardCounts(tuning));

            foreach (int seed in Seeds)
            {
                int[] counts = CountHazards(Generate(seed, tuning));
                CollectionAssert.AreEqual(new[] { 4, 4, 0, 8 }, counts, "seed " + seed);
            }
        }

        [Test]
        public void DefaultHazardsAreAllPlacedAndNeverExceedThePlan()
        {
            var tuning = new MarshGenTuning();
            int[] planned = MarshGenerator.PlanHazardCounts(tuning);
            int plannedTotal = 0;
            foreach (int n in planned) plannedTotal += n;
            Assert.Greater(plannedTotal, 0);

            foreach (int seed in Seeds)
            {
                MarshLayout layout = Generate(seed);
                int[] counts = CountHazards(layout);
                for (int i = 0; i < planned.Length; i++)
                    Assert.LessOrEqual(counts[i], planned[i], "seed " + seed + " " + (HazardLook)i);
                Assert.AreEqual(plannedTotal, layout.Hazards.Count, "seed " + seed + ": the default map has room for every plant.");

                for (int i = 0; i < layout.Hazards.Count; i++)
                    for (int j = i + 1; j < layout.Hazards.Count; j++)
                        Assert.GreaterOrEqual((layout.Hazards[i].Position - layout.Hazards[j].Position).magnitude + Tolerance, tuning.HazardSpacing);
            }
        }

        [Test]
        public void ZeroHazardFrequencyMeansNoHazards()
        {
            MarshLayout layout = Generate(4, new MarshGenTuning { HazardFrequency = 0f });
            Assert.AreEqual(0, layout.Hazards.Count);
        }

        [Test]
        public void HazardsAreNotPlacedInPonds()
        {
            foreach (int seed in Seeds)
            {
                MarshLayout layout = Generate(seed);
                foreach (MarshHazardSpot h in layout.Hazards)
                    foreach (MarshPond p in layout.Ponds)
                        Assert.Greater((h.Position - p.Center).magnitude, p.OuterRadius, "seed " + seed);
            }
        }

        // ---------- Food ----------

        [Test]
        public void FoodIsSpreadAcrossTheWholeMap()
        {
            const int cols = 2, rows = 4;
            foreach (int seed in Seeds)
            {
                MarshLayout layout = Generate(seed);
                Rect play = layout.PlayableBounds;
                var perRegion = new int[cols * rows];
                bool hasNectar = false, hasLeaf = false;
                foreach (MarshFoodPatch f in layout.FoodPatches)
                {
                    int cx = Mathf.Clamp((int)((f.Center.x - play.xMin) / play.width * cols), 0, cols - 1);
                    int cz = Mathf.Clamp((int)((f.Center.y - play.yMin) / play.height * rows), 0, rows - 1);
                    perRegion[cz * cols + cx]++;
                    hasNectar |= f.Kind == FoodKind.Nectar;
                    hasLeaf |= f.Kind == FoodKind.Leaf;
                    foreach (MarshPond p in layout.Ponds)
                        Assert.Greater((f.Center - p.Center).magnitude, p.OuterRadius, "seed " + seed + " food in a pond");
                }
                Assert.IsTrue(hasNectar && hasLeaf, "seed " + seed);
                for (int i = 0; i < perRegion.Length; i++)
                    Assert.Greater(perRegion[i], 0, "seed " + seed + ": region " + i + " has no food.");
            }
        }

        // ---------- Helpers ----------

        private static int[] CountHazards(MarshLayout layout)
        {
            var counts = new int[4];
            foreach (MarshHazardSpot h in layout.Hazards) counts[(int)h.Plant]++;
            return counts;
        }

        private static void AssertCircleInside(Rect area, Vector2 centre, float radius, string what)
        {
            Assert.GreaterOrEqual(centre.x - radius, area.xMin - Tolerance, what);
            Assert.LessOrEqual(centre.x + radius, area.xMax + Tolerance, what);
            Assert.GreaterOrEqual(centre.y - radius, area.yMin - Tolerance, what);
            Assert.LessOrEqual(centre.y + radius, area.yMax + Tolerance, what);
        }

        private static void AssertSameLayout(MarshLayout a, MarshLayout b)
        {
            Assert.AreEqual(a.Seed, b.Seed);
            Assert.AreEqual(a.Bounds, b.Bounds);
            Assert.AreEqual(a.Terrain.CountX, b.Terrain.CountX);
            Assert.AreEqual(a.Terrain.CountZ, b.Terrain.CountZ);
            for (int z = 0; z < a.Terrain.CountZ; z++)
                for (int x = 0; x < a.Terrain.CountX; x++)
                    Assert.AreEqual(a.Terrain[x, z], b.Terrain[x, z]);

            Assert.AreEqual(a.Ponds.Count, b.Ponds.Count);
            for (int i = 0; i < a.Ponds.Count; i++)
            {
                Assert.AreEqual(a.Ponds[i].Center, b.Ponds[i].Center);
                Assert.AreEqual(a.Ponds[i].Radius, b.Ponds[i].Radius);
                CollectionAssert.AreEqual(a.Ponds[i].Outline, b.Ponds[i].Outline);
            }
            CollectionAssert.AreEqual(a.ReedBeds, b.ReedBeds);
            CollectionAssert.AreEqual(a.Obstacles, b.Obstacles);
            CollectionAssert.AreEqual(a.FoodPatches, b.FoodPatches);
            CollectionAssert.AreEqual(a.Hazards, b.Hazards);
            CollectionAssert.AreEqual(a.NpcSpawnZones, b.NpcSpawnZones);
            CollectionAssert.AreEqual(a.PlayerSpawns, b.PlayerSpawns);
        }
    }
}
