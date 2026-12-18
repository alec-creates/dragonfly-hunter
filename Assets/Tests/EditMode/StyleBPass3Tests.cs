using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    /// <summary>Style B pass 3: set dressing, the under-water pond meshes, the mantis camera rig and the new palette rules.</summary>
    public class StyleBPass3Tests
    {
        private static readonly int[] Seeds = { 0, 7, 42, 424242, -1, 20261217 };

        private static MarshLayout Generate(int seed) => MarshGenerator.Generate(seed, new MarshGenTuning());

        private readonly List<Object> made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in made) Object.DestroyImmediate(o);
            made.Clear();
        }

        // ---------- Set dressing ----------

        [Test]
        public void TheSameSeedGivesTheSameDressing()
        {
            foreach (int seed in Seeds)
            {
                List<MarshDressItem> a = MarshDressingPlanner.Plan(Generate(seed), null);
                List<MarshDressItem> b = MarshDressingPlanner.Plan(Generate(seed), null);
                Assert.AreEqual(a.Count, b.Count, "seed " + seed);
                for (int i = 0; i < a.Count; i++)
                {
                    Assert.AreEqual(a[i].Kind, b[i].Kind);
                    Assert.AreEqual(a[i].Position, b[i].Position);
                    Assert.AreEqual(a[i].Size, b[i].Size);
                    Assert.AreEqual(a[i].Yaw, b[i].Yaw);
                }
            }
        }

        [Test]
        public void DressingNeverChangesTheLayoutOrItsHash()
        {
            foreach (int seed in Seeds)
            {
                MarshLayout layout = Generate(seed);
                ulong before = layout.ComputeHash();
                int obstacles = layout.Obstacles.Count, reeds = layout.ReedBeds.Count;
                MarshDressingPlanner.Plan(layout, new MarshDressingTuning());
                Assert.AreEqual(before, layout.ComputeHash(), "seed " + seed);
                Assert.AreEqual(before, Generate(seed).ComputeHash(), "a fresh build still matches");
                Assert.AreEqual(obstacles, layout.Obstacles.Count);
                Assert.AreEqual(reeds, layout.ReedBeds.Count);
            }
        }

        [Test]
        public void DifferentSeedsDressDifferently()
        {
            List<MarshDressItem> a = MarshDressingPlanner.Plan(Generate(1), null);
            List<MarshDressItem> b = MarshDressingPlanner.Plan(Generate(2), null);
            Assert.IsFalse(a.Count == b.Count && a[0].Position == b[0].Position);
        }

        [Test]
        public void TheMarshIsPackedWithEveryKind()
        {
            List<MarshDressItem> items = MarshDressingPlanner.Plan(Generate(424242), null);
            var counts = new Dictionary<MarshDressKind, int>();
            foreach (MarshDressItem item in items) counts[item.Kind] = counts.TryGetValue(item.Kind, out int n) ? n + 1 : 1;
            foreach (MarshDressKind kind in System.Enum.GetValues(typeof(MarshDressKind)))
                Assert.Greater(counts.TryGetValue(kind, out int c) ? c : 0, 0, kind + " is placed");
            Assert.Greater(counts[MarshDressKind.TallReed], 300, "plenty of tall framing reeds");
            Assert.Greater(counts[MarshDressKind.Grass], 2000, "dense grass");
        }

        [Test]
        public void LandDressingStaysOutOfTheWaterAndPadsStayOnIt()
        {
            foreach (int seed in Seeds)
            {
                MarshLayout layout = Generate(seed);
                foreach (MarshDressItem item in MarshDressingPlanner.Plan(layout, null))
                {
                    var p = new Vector2(item.Position.x, item.Position.z);
                    bool wet = MarshDressingPlanner.InAnyPond(layout, p);
                    if (item.Kind == MarshDressKind.ShorePad) Assert.IsTrue(wet, "a pad floats on a pond");
                    else if (item.Kind == MarshDressKind.TallReed || item.Kind == MarshDressKind.Reed)
                    {
                        if (!wet) continue;
                        // Shore reeds may stand only just into the shallows.
                        float nearest = float.MaxValue;
                        foreach (MarshPond pond in layout.Ponds)
                        {
                            if (!MarshLayoutQueries.InWater(pond, p)) continue;
                            Vector2 d = p - pond.Center;
                            nearest = Mathf.Min(nearest, MarshLayoutQueries.ShoreDistance(pond, d.normalized) - d.magnitude);
                        }
                        Assert.LessOrEqual(nearest, 0.61f, "a reed in the water stands by the shore");
                    }
                    else Assert.IsFalse(wet, item.Kind + " stays on land");
                    Assert.IsTrue(layout.Bounds.Contains(p), "inside the marsh");
                }
            }
        }

        [Test]
        public void NothingIsDressedOnAPlayerStart()
        {
            var tuning = new MarshDressingTuning();
            foreach (int seed in Seeds)
            {
                MarshLayout layout = Generate(seed);
                foreach (MarshDressItem item in MarshDressingPlanner.Plan(layout, tuning))
                {
                    foreach (MarshPlayerSpawn spawn in layout.PlayerSpawns)
                    {
                        var p = new Vector2(item.Position.x, item.Position.z);
                        Assert.GreaterOrEqual((p - spawn.Position).magnitude, tuning.SpawnClearance * 0.7f - 1e-4f);
                    }
                }
            }
        }

        [Test]
        public void TheBudgetCapsTheDressing()
        {
            List<MarshDressItem> items = MarshDressingPlanner.Plan(Generate(5), new MarshDressingTuning { MaxItems = 100 });
            Assert.AreEqual(100, items.Count);
        }

        [Test]
        public void DressingMeshesBatchByKindAndLeaveMushroomsToTheGlow()
        {
            List<MarshDressItem> items = MarshDressingPlanner.Plan(Generate(424242), null);
            List<MarshDressingMeshes.Batch> batches = MarshDressingMeshes.Build(items);
            foreach (MarshDressingMeshes.Batch b in batches) made.Add(b.Mesh);
            Assert.Greater(batches.Count, 4);
            Assert.Less(batches.Count, 200, "a handful of draw calls, not one per item");
            long tris = 0;
            foreach (MarshDressingMeshes.Batch b in batches)
            {
                Assert.AreNotEqual(MarshDressKind.Mushroom, b.Kind);
                Assert.Greater(b.Mesh.vertexCount, 0);
                tris += b.Mesh.triangles.Length / 3;
            }
            Assert.Less(tris, 220000, "the dressing stays inside its triangle budget");
            int mushrooms = 0;
            foreach (MarshDressItem item in items) if (item.Kind == MarshDressKind.Mushroom) mushrooms++;
            Assert.AreEqual(mushrooms, MarshDressingMeshes.MushroomSpots(items).Count);
            List<MarshDressingMeshes.Batch> again = MarshDressingMeshes.Build(items);
            Assert.AreEqual(batches.Count, again.Count);
            for (int i = 0; i < again.Count; i++)
            {
                made.Add(again[i].Mesh);
                Assert.AreEqual(batches[i].Kind, again[i].Kind);
                Assert.AreEqual(batches[i].Mesh.vertexCount, again[i].Mesh.vertexCount);
            }
        }

        // ---------- Under water ----------

        [Test]
        public void TheUnderwaterFloorStaysNearTheColliderFloor()
        {
            Mesh floor = UnderwaterMeshes.Floor(20f, 2f, 3);
            made.Add(floor);
            foreach (Vector3 v in floor.vertices)
            {
                Assert.LessOrEqual(Mathf.Abs(v.y), UnderwaterMeshes.FloorBump + 1e-4f);
                Assert.LessOrEqual(Mathf.Abs(v.x), 20.001f);
            }
            Mesh again = UnderwaterMeshes.Floor(20f, 2f, 3);
            made.Add(again);
            Assert.AreEqual(floor.vertices, again.vertices, "seeded");
        }

        [Test]
        public void UnderwaterStonesKeepOffTheNurseries()
        {
            var clear = new List<Vector3> { new Vector3(0f, 3.6f, 0f), new Vector3(11f, 3.6f, 0f), new Vector3(-11f, 3.6f, 0f) };
            Mesh stones = UnderwaterMeshes.Stones(20f, 60, 0.2f, 0.7f, clear, 9);
            made.Add(stones);
            Assert.Greater(stones.vertexCount, 0);
            foreach (Vector3 v in stones.vertices)
                foreach (Vector3 c in clear)
                    Assert.Greater(new Vector2(v.x - c.x, v.z - c.z).magnitude, c.y - 0.7f, "a stone may only lean over the edge");
        }

        [Test]
        public void PadsFloatAtTheSurfaceAndTheirStemsReachTheFloor()
        {
            Mesh pads = UnderwaterMeshes.Pads(20f, 4f, 10, false, 5);
            Mesh stems = UnderwaterMeshes.Pads(20f, 4f, 10, true, 5);
            made.Add(pads);
            made.Add(stems);
            foreach (Vector3 v in pads.vertices) Assert.That(v.y, Is.InRange(3.9f, 4.1f));
            Assert.AreEqual(0f, stems.bounds.min.y, 1e-3f);
            Assert.AreEqual(4f, stems.bounds.max.y, 0.05f);
            Assert.AreEqual(7, UnderwaterMeshes.ShaftFeet(20f, 7, 1).Count);
        }

        // ---------- Mantis camera ----------

        [Test]
        public void TheMantisCameraSitsCloseBehindLowAndSlow()
        {
            MantisCameraTuning t = MantisCameraTuning.Default;
            Assert.That(t.DistanceBodyLengths, Is.InRange(1.5f, 3f));
            ChaseRig rig = t.Rig(0.9f);
            Vector3 cam = rig.Desired(Vector3.zero, Quaternion.identity);
            Assert.AreEqual(t.DistanceBodyLengths * 0.9f, new Vector2(cam.x, cam.z).magnitude, 1e-4f, "at its distance");
            Assert.Less(cam.z, 0f, "behind");
            Assert.Greater(cam.y, 0f, "slightly above");
            Assert.Less(cam.y, 1.2f, "lower than the dragonfly's chase camera");
            Assert.Greater(rig.SmoothTime, 0.06f, "slower than the dragonfly's chase camera");
            Assert.Greater(rig.Aim(Vector3.zero, Quaternion.identity).z, 0f, "looks past the head");
            Vector3 fallback = t.Rig(0f).Desired(Vector3.zero, Quaternion.identity);
            Assert.AreEqual(t.FallbackBodyLength * t.DistanceBodyLengths, new Vector2(fallback.x, fallback.z).magnitude, 1e-4f);
        }

        [Test]
        public void TheRigPullsInAgainstWallsButNeverIntoTheMantis()
        {
            ChaseRig rig = MantisCameraTuning.Default.Rig(1f);
            Assert.AreEqual(2.4f, rig.Reach(2.4f, -1f), 1e-5f, "no hit, full distance");
            Assert.AreEqual(2.4f, rig.Reach(2.4f, 3f), 1e-5f, "a hit past the camera changes nothing");
            Assert.AreEqual(1.5f - rig.CollisionRadius, rig.Reach(2.4f, 1.5f), 1e-5f);
            Assert.AreEqual(rig.MinDistance, rig.Reach(2.4f, 0.05f), 1e-5f);
            Assert.AreEqual(1f + rig.GroundClearance, rig.AboveGround(0.5f, 1f), 1e-5f);
            Assert.AreEqual(3f, rig.AboveGround(3f, 1f), 1e-5f);
        }

        [Test]
        public void TheMantisSettingsCarryTheCamera()
        {
            MantisSettings settings = ScriptableObject.CreateInstance<MantisSettings>();
            made.Add(settings);
            Assert.AreEqual(MantisCameraTuning.Default.DistanceBodyLengths, settings.Camera.DistanceBodyLengths, 1e-5f);
            Assert.AreEqual(MantisCameraTuning.Default.PositionSmoothTime, MantisSettings.Load().Camera.PositionSmoothTime, 1e-5f);
            Assert.AreEqual(MantisCameraTuning.Default.TurnSharpness, MantisSettings.Load().Camera.TurnSharpness, 1e-5f);
        }

        [Test]
        public void TheMantisCameraFollowsTightlyWithoutDrifting()
        {
            // Playtest: 0.22 s / turn 5 felt loose and floaty. Keep it snappy, still a touch softer than the dragonfly's 0.06.
            MantisCameraTuning t = MantisSettings.Load().Camera;
            Assert.That(t.PositionSmoothTime, Is.GreaterThan(0.06f).And.LessThanOrEqualTo(0.12f));
            Assert.That(t.TurnSharpness, Is.GreaterThanOrEqualTo(10f));
        }

        // ---------- Light and colour ----------

        [Test]
        public void TheGoalBeaconFadesAsTheCameraComesClose()
        {
            Assert.AreEqual(0f, GoalBeaconGlow.DistanceFade(2f), 1e-5f);
            Assert.AreEqual(1f, GoalBeaconGlow.DistanceFade(40f), 1e-5f);
            Assert.Less(GoalBeaconGlow.DistanceFade(10f), GoalBeaconGlow.DistanceFade(18f));
        }

        [Test]
        public void TheMoonTakesTheShaftsOnlyOnceItOutshinesTheSun()
        {
            Assert.IsFalse(LightShafts.MoonTakesOver(1f, 0f));
            Assert.IsFalse(LightShafts.MoonTakesOver(0.8f, 0.5f));
            Assert.IsTrue(LightShafts.MoonTakesOver(0.1f, 0.9f));
            Assert.IsFalse(LightShafts.MoonTakesOver(0f, 0f));
        }

        [Test]
        public void TheGradePullsSaturationBackAndTheBeaconCoolsAtNight()
        {
            MarshPalette palette = ScriptableObject.CreateInstance<MarshPalette>();
            made.Add(palette);
            Assert.Less(palette.day.grade.saturation, 0f, "day colour pulled back");
            Assert.Less(palette.night.grade.saturation, palette.day.grade.saturation, "night pulled back further");
            Assert.AreEqual((palette.day.grade.saturation + palette.sunset.grade.saturation) * 0.5f, palette.GradeAt(0.25f).saturation, 1e-4f);
            Assert.Greater(palette.GoalBeaconAt(0f).r, palette.GoalBeaconAt(0f).b, "a warm shaft by day");
            Assert.Greater(palette.GoalBeaconAt(1f).b, palette.GoalBeaconAt(1f).r, "a cool moonbeam at night");
            Assert.Greater(palette.fungusGlow.r, palette.fungusGlow.g * 1.8f, "the mushrooms glow warm orange");
            Assert.Greater(palette.night.fog.b, palette.night.fog.g, "the night air is cool");
            Assert.Less(palette.night.fog.b - palette.night.fog.r, 0.05f, "but a grey-blue, not a saturated navy");
            Assert.That(palette.mantisFill, Is.InRange(0.05f, 0.5f));
            MarshPalette asset = MarshPalette.Load();
            Assert.Less(asset.day.grade.saturation, 0f, "the asset carries the pulled-back saturation");
        }
    
        [Test]
        public void MantisRigPartsReedsOnlyBetweenCameraAndBody()
        {
            ChaseRig rig = MantisCameraTuning.Default.Rig(1f);
            Vector2 part = rig.ReedPart(2.5f);
            Assert.Greater(part.y, 0f);
            Assert.Greater(part.x, part.y, "widest at the lens, narrow at the mantis");
            Assert.Less(part.x, 2.5f, "a corridor, not the whole view");
            Assert.AreEqual(Vector2.zero, rig.ReedPart(0f));
        }
    }
}
