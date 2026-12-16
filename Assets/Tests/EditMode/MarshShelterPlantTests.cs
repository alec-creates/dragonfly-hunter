using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class MarshShelterPlantTests
    {
        private const float Tolerance = 1e-3f;

        private static readonly int[] Seeds = { 0, 1, 7, 42, 1337, -1, int.MaxValue, int.MinValue, 20261216, -987654 };

        private static MarshLayout Generate(int seed, MarshGenTuning tuning = null) =>
            MarshGenerator.Generate(seed, tuning ?? new MarshGenTuning());

        // ---------- Placement determinism ----------

        [Test]
        public void SameSeedPlacesTheSameShelterPlants()
        {
            foreach (int seed in Seeds)
            {
                MarshLayout a = Generate(seed);
                MarshLayout b = Generate(seed);
                Assert.AreEqual(a.ShelterPlants.Count, b.ShelterPlants.Count, "seed " + seed);
                for (int i = 0; i < a.ShelterPlants.Count; i++)
                {
                    MarshShelterPlant x = a.ShelterPlants[i];
                    MarshShelterPlant y = b.ShelterPlants[i];
                    Assert.AreEqual(x.Kind, y.Kind);
                    Assert.AreEqual(x.PondIndex, y.PondIndex);
                    Assert.AreEqual(x.Position, y.Position);
                    Assert.AreEqual(x.Yaw, y.Yaw);
                    Assert.AreEqual(x.Size, y.Size);
                }
                Assert.AreEqual(a.ComputeHash(), b.ComputeHash(), "seed " + seed);
            }
        }

        [Test]
        public void LayoutHashCoversTheShelterPlants()
        {
            var none = new MarshGenTuning { SkunkCabbagePerPond = 0, ArrowheadPerPond = 0 };
            foreach (int seed in Seeds)
            {
                MarshLayout with = Generate(seed);
                if (with.ShelterPlants.Count == 0) continue;
                Assert.AreNotEqual(with.ComputeHash(), Generate(seed, none).ComputeHash(),
                    "A client missing the shelter plants must not match the host's hash (seed " + seed + ").");
            }
        }

        [Test]
        public void ShelterPlantTuningMovesNothingElse()
        {
            var none = new MarshGenTuning { SkunkCabbagePerPond = 0, ArrowheadPerPond = 0 };
            var many = new MarshGenTuning { SkunkCabbagePerPond = 8, ArrowheadPerPond = 9, BroadLeafSizeMin = 1.2f, BroadLeafSizeMax = 1.6f };
            foreach (int seed in Seeds)
            {
                MarshLayout baseline = Generate(seed);
                foreach (MarshGenTuning tuning in new[] { none, many })
                {
                    MarshLayout other = Generate(seed, tuning);
                    AssertSame(baseline.Ponds.Count, other.Ponds.Count, i => baseline.Ponds[i].Center, i => other.Ponds[i].Center);
                    AssertSame(baseline.ReedBeds.Count, other.ReedBeds.Count, i => baseline.ReedBeds[i].Center, i => other.ReedBeds[i].Center);
                    AssertSame(baseline.Obstacles.Count, other.Obstacles.Count, i => baseline.Obstacles[i].Position, i => other.Obstacles[i].Position);
                    AssertSame(baseline.Hazards.Count, other.Hazards.Count, i => baseline.Hazards[i].Position, i => other.Hazards[i].Position);
                    AssertSame(baseline.FoodPatches.Count, other.FoodPatches.Count, i => baseline.FoodPatches[i].Center, i => other.FoodPatches[i].Center);
                    AssertSame(baseline.PlayerSpawns.Count, other.PlayerSpawns.Count, i => baseline.PlayerSpawns[i].Position, i => other.PlayerSpawns[i].Position);
                    AssertSame(baseline.NpcSpawnZones.Count, other.NpcSpawnZones.Count, i => baseline.NpcSpawnZones[i].Center, i => other.NpcSpawnZones[i].Center);
                }
            }
        }

        [Test]
        public void CountsFollowTheTuning()
        {
            var tuning = new MarshGenTuning { SkunkCabbagePerPond = 2, ArrowheadPerPond = 3 };
            int skunk = 0, arrow = 0, planned = 0;
            foreach (int seed in Seeds)
            {
                MarshLayout layout = Generate(seed, tuning);
                var perPond = new int[layout.Ponds.Count, 2];
                foreach (MarshShelterPlant plant in layout.ShelterPlants) perPond[plant.PondIndex, (int)plant.Kind]++;
                for (int p = 0; p < layout.Ponds.Count; p++)
                {
                    Assert.LessOrEqual(perPond[p, 0], 2, "skunk cabbages at pond " + p);
                    Assert.LessOrEqual(perPond[p, 1], 3, "arrowheads at pond " + p);
                    skunk += perPond[p, 0];
                    arrow += perPond[p, 1];
                }
                planned += layout.Ponds.Count;
            }
            // Crowded shores can drop a plant, but most should fit.
            Assert.Greater(skunk, planned * 2 * 0.6f, "skunk cabbages placed");
            Assert.Greater(arrow, planned * 3 * 0.6f, "arrowheads placed");

            Assert.AreEqual(0, Generate(42, new MarshGenTuning { SkunkCabbagePerPond = 0, ArrowheadPerPond = 0 }).ShelterPlants.Count);
        }

        [Test]
        public void SkunkCabbageGrowsOnTheBankAndArrowheadInTheShallows()
        {
            foreach (int seed in Seeds)
            {
                MarshLayout layout = Generate(seed);
                foreach (MarshShelterPlant plant in layout.ShelterPlants)
                {
                    MarshPond pond = layout.Ponds[plant.PondIndex];
                    Vector2 offset = plant.Position - pond.Center;
                    float shore = MarshLayoutQueries.ShoreDistance(pond, offset.normalized);
                    float past = offset.magnitude - shore;
                    if (plant.Kind == MarshShelterPlantKind.SkunkCabbage)
                    {
                        foreach (MarshPond any in layout.Ponds)
                            Assert.IsFalse(MarshLayoutQueries.InWater(any, plant.Position), "skunk cabbage in water, seed " + seed);
                        Assert.That(past, Is.InRange(0.4f - 0.01f, 2f + 0.01f), "skunk cabbage distance from shore, seed " + seed);
                    }
                    else
                    {
                        Assert.IsTrue(MarshLayoutQueries.InWater(pond, plant.Position), "arrowhead on land, seed " + seed);
                        Assert.That(-past, Is.InRange(0.3f - 0.01f, 1.2f + 0.01f), "arrowhead depth into the pond, seed " + seed);
                    }
                    Assert.That(plant.Size, Is.InRange(0.85f, 1.25f));
                }
            }
        }

        [Test]
        public void ShelterPlantsKeepClearOfSpawnsHazardsAndObstacles()
        {
            foreach (int seed in Seeds)
            {
                MarshLayout layout = Generate(seed);
                Rect playable = layout.PlayableBounds;
                foreach (MarshShelterPlant plant in layout.ShelterPlants)
                {
                    float reach = MarshShelters.CanopyRadius(plant.Kind, plant.Size);
                    Assert.IsTrue(plant.Position.x - reach >= playable.xMin - Tolerance && plant.Position.x + reach <= playable.xMax + Tolerance
                                  && plant.Position.y - reach >= playable.yMin - Tolerance && plant.Position.y + reach <= playable.yMax + Tolerance);
                    foreach (MarshPlayerSpawn s in layout.PlayerSpawns)
                        Assert.GreaterOrEqual((plant.Position - s.Position).magnitude, reach + 2f - Tolerance, "near a player spawn");
                    foreach (MarshObstacle o in layout.Obstacles)
                        Assert.GreaterOrEqual((plant.Position - o.Position).magnitude, o.Radius + reach - Tolerance, "inside a log or rock");
                    foreach (MarshHazardSpot h in layout.Hazards)
                        Assert.GreaterOrEqual((plant.Position - h.Position).magnitude, 1.5f + reach - Tolerance, "inside a hazard plant");
                }
            }
        }

        // ---------- Shelter coverage ----------

        [Test]
        public void EveryShelterPlantKeepsTheRainOffABugUnderItsLeaves()
        {
            foreach (int seed in Seeds)
            {
                MarshLayout layout = Generate(seed);
                foreach (MarshShelterPlant plant in layout.ShelterPlants)
                {
                    float baseHeight = MarshShelters.BaseHeight(layout, plant);
                    ShelterZone zone = MarshShelters.ForPlant(plant, baseHeight);
                    float height = MarshShelters.CanopyHeight(plant.Kind, plant.Size);
                    float radius = MarshShelters.CanopyRadius(plant.Kind, plant.Size);
                    var centre = new Vector3(plant.Position.x, baseHeight, plant.Position.y);

                    // A moth hovering low in the middle, halfway out under the leaves, and skimming the ground or water.
                    Assert.IsTrue(zone.Covers(centre + Vector3.up * 0.3f), plant.Kind + " middle");
                    Assert.IsTrue(zone.Covers(centre + new Vector3(radius * 0.6f, height * 0.5f, 0f)), plant.Kind + " under the leaves");
                    Assert.IsTrue(zone.Covers(centre + new Vector3(0f, -0.1f, radius * 0.5f)), plant.Kind + " skimming the base");
                    // Not above the canopy or out past its reach.
                    Assert.IsFalse(zone.Covers(centre + Vector3.up * (height + 0.2f)), plant.Kind + " above");
                    Assert.IsFalse(zone.Covers(centre + new Vector3(radius + 0.2f, height * 0.5f, 0f)), plant.Kind + " beside");
                }
            }
        }

        [Test]
        public void ArrowheadStandsOnThePondWater()
        {
            MarshLayout layout = Generate(42);
            foreach (MarshShelterPlant plant in layout.ShelterPlants)
            {
                if (plant.Kind != MarshShelterPlantKind.Arrowhead) continue;
                float water = MarshLayoutQueries.WaterLevel(layout, layout.Ponds[plant.PondIndex]);
                Assert.AreEqual(water, MarshShelters.BaseHeight(layout, plant), Tolerance);
            }
        }

        [Test]
        public void PlantMeshesMatchTheirShelter()
        {
            foreach (MarshShelterPlantKind kind in new[] { MarshShelterPlantKind.SkunkCabbage, MarshShelterPlantKind.Arrowhead })
            {
                for (int seed = 0; seed < 8; seed++)
                {
                    Mesh mesh = ShelterPlantMeshes.Plant(kind, seed);
                    try
                    {
                        float height = MarshShelters.CanopyHeight(kind, 1f);
                        float radius = MarshShelters.CanopyRadius(kind, 1f);
                        Bounds b = mesh.bounds;
                        Assert.That(b.max.y, Is.InRange(height * 0.75f, height * 1.2f), kind + " canopy top");
                        float spread = Mathf.Max(Mathf.Max(-b.min.x, b.max.x), Mathf.Max(-b.min.z, b.max.z));
                        Assert.That(spread, Is.InRange(radius * 0.6f, radius * 1.4f), kind + " spread");

                        var uvs = new List<Vector2>();
                        mesh.GetUVs(0, uvs);
                        Assert.AreEqual(mesh.vertexCount, uvs.Count);
                        foreach (Vector2 uv in uvs)
                        {
                            Assert.That(uv.x, Is.InRange(0f, 1f));
                            Assert.That(uv.y, Is.InRange(0f, 1f));
                        }
                        Assert.Greater(mesh.triangles.Length, 0);
                    }
                    finally
                    {
                        Object.DestroyImmediate(mesh);
                    }
                }
            }
        }

        [Test]
        public void FrondMeshRunsItsUvAlongTheFrond()
        {
            Mesh mesh = ShelterPlantMeshes.Frond(0.2f, 0.8f, 0.5f);
            try
            {
                var vertices = new List<Vector3>();
                var uvs = new List<Vector2>();
                mesh.GetVertices(vertices);
                mesh.GetUVs(0, uvs);
                for (int i = 0; i < vertices.Count; i++)
                {
                    Assert.AreEqual(Mathf.Lerp(0.2f, 0.8f, vertices[i].z + 0.5f), uvs[i].y, Tolerance);
                    Assert.AreEqual(0.5f, uvs[i].x, Tolerance);
                }
                Assert.That(mesh.bounds.extents.z, Is.EqualTo(0.5f).Within(Tolerance));
                Assert.LessOrEqual(mesh.bounds.extents.x, 0.5f + Tolerance);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void BigLilyPadsShelterSmallBugs()
        {
            var big = new MarshLilyPad(0, new Vector3(3f, -0.4f, 5f), 1f, 0f, false, false);
            var small = new MarshLilyPad(0, new Vector3(3f, -0.4f, 5f), 0.5f, 0f, false, false);

            Assert.IsTrue(MarshShelters.ForLilyPad(big, 0.85f, 0.45f, out ShelterZone zone));
            Assert.IsTrue(zone.Covers(big.Position + Vector3.up * 0.2f), "hugging the pad");
            Assert.IsTrue(zone.Covers(big.Position + new Vector3(0.7f, 0.1f, 0f)), "near the rim");
            Assert.IsFalse(zone.Covers(big.Position + Vector3.up * 0.6f), "flying over it");
            Assert.IsFalse(zone.Covers(big.Position + new Vector3(1.2f, 0.1f, 0f)), "past the rim");

            Assert.IsFalse(MarshShelters.ForLilyPad(small, 0.85f, 0.45f, out _), "a small pad is no shelter");
            Assert.IsFalse(MarshShelters.ForLilyPad(big, 0.85f, 0f, out _), "no height, no shelter");
        }

        [Test]
        public void GeneratedPondsHaveSomeShelteringLilyPads()
        {
            var tuning = new MarshAmbientTuning();
            int sheltering = 0;
            foreach (int seed in Seeds)
            {
                MarshAmbientLayout ambient = MarshAmbientPlanner.Plan(Generate(seed), tuning);
                foreach (MarshLilyPad pad in ambient.LilyPads)
                    if (MarshShelters.ForLilyPad(pad, tuning.LilyPadShelterMinSize, tuning.LilyPadShelterHeight, out _)) sheltering++;
            }
            Assert.Greater(sheltering, Seeds.Length, "most marshes should have a few big pads to hide under");
        }

        [Test]
        public void OnlySmallBugsFitUnderLowShelter()
        {
            Assert.IsTrue(WeatherEffects.FitsLowShelter(SpeciesId.Moth));
            Assert.IsFalse(WeatherEffects.FitsLowShelter(SpeciesId.Dragonfly));
            Assert.IsFalse(WeatherEffects.FitsLowShelter(SpeciesId.PrayingMantis));
        }

        // ---------- Pond geometry ----------

        [Test]
        public void ShoreDistanceAndInWaterFollowTheOutline()
        {
            var outline = new Vector2[32];
            var centre = new Vector2(10f, -4f);
            for (int i = 0; i < outline.Length; i++)
            {
                float a = i * Mathf.PI * 2f / outline.Length;
                outline[i] = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 5f;
            }
            var pond = new MarshPond(centre, 5f, 5f, outline);
            foreach (Vector2 dir in new[] { Vector2.right, Vector2.up, new Vector2(-0.6f, 0.8f), new Vector2(0.28f, -0.96f) })
                Assert.AreEqual(5f, MarshLayoutQueries.ShoreDistance(pond, dir), 0.05f);

            Assert.IsTrue(MarshLayoutQueries.InWater(pond, centre));
            Assert.IsTrue(MarshLayoutQueries.InWater(pond, centre + new Vector2(4.5f, 0f)));
            Assert.IsFalse(MarshLayoutQueries.InWater(pond, centre + new Vector2(5.5f, 0f)));
            Assert.IsFalse(MarshLayoutQueries.InWater(pond, centre + new Vector2(0f, -7f)));
        }

        [Test]
        public void SanitizedTuningKeepsShelterPlantNumbersUsable()
        {
            MarshGenTuning t = new MarshGenTuning
            {
                SkunkCabbagePerPond = -3, ArrowheadPerPond = -1, BroadLeafSizeMin = -1f, BroadLeafSizeMax = 0f,
            }.Sanitized();
            Assert.AreEqual(0, t.SkunkCabbagePerPond);
            Assert.AreEqual(0, t.ArrowheadPerPond);
            Assert.Greater(t.BroadLeafSizeMin, 0f);
            Assert.GreaterOrEqual(t.BroadLeafSizeMax, t.BroadLeafSizeMin);
        }

        private static void AssertSame(int countA, int countB, System.Func<int, Vector2> a, System.Func<int, Vector2> b)
        {
            Assert.AreEqual(countA, countB);
            for (int i = 0; i < countA; i++) Assert.AreEqual(a(i), b(i));
        }
    }
}
