using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class MarshAmbientPlannerTests
    {
        private const float Tolerance = 1e-3f;

        private static readonly int[] Seeds = { 0, 1, 7, 42, 1337, -1, int.MaxValue, int.MinValue, 20261216, -987654 };

        private static MarshLayout Generate(int seed) => MarshGenerator.Generate(seed, new MarshGenTuning());

        private static MarshAmbientLayout Plan(int seed, MarshAmbientTuning tuning = null) =>
            MarshAmbientPlanner.Plan(Generate(seed), tuning ?? new MarshAmbientTuning());

        // ---------- Determinism ----------

        [Test]
        public void SameSeedGivesTheSameAmbientLife()
        {
            foreach (int seed in Seeds)
            {
                MarshAmbientLayout a = Plan(seed);
                MarshAmbientLayout b = Plan(seed);
                AssertSame(a, b, "seed " + seed);
            }
        }

        [Test]
        public void SettingsAssetDefaultsMatchTheTuningDefaults()
        {
            var settings = ScriptableObject.CreateInstance<MarshGenSettings>();
            try
            {
                MarshLayout layout = Generate(99);
                AssertSame(MarshAmbientPlanner.Plan(layout, settings.ToAmbientTuning()), MarshAmbientPlanner.Plan(layout, new MarshAmbientTuning()), "defaults");
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }

        [Test]
        public void DifferentSeedsPlaceLilyPadsDifferently()
        {
            int differing = 0;
            for (int i = 0; i + 1 < Seeds.Length; i++)
            {
                IReadOnlyList<MarshLilyPad> a = Plan(Seeds[i]).LilyPads;
                IReadOnlyList<MarshLilyPad> b = Plan(Seeds[i + 1]).LilyPads;
                if (a.Count != b.Count || (a.Count > 0 && a[0].Position != b[0].Position)) differing++;
            }
            Assert.Greater(differing, (Seeds.Length - 1) / 2);
        }

        // ---------- Lily pads ----------

        [Test]
        public void EveryMarshWithPondsGetsLilyPads()
        {
            foreach (int seed in Seeds)
            {
                MarshLayout layout = Generate(seed);
                if (layout.Ponds.Count == 0) continue;
                Assert.Greater(MarshAmbientPlanner.Plan(layout, new MarshAmbientTuning()).LilyPads.Count, 0, "seed " + seed);
            }
        }

        [Test]
        public void LilyPadsFloatOnTheirPondAndNeverOverlap()
        {
            var tuning = new MarshAmbientTuning();
            foreach (int seed in Seeds)
            {
                MarshLayout layout = Generate(seed);
                IReadOnlyList<MarshLilyPad> pads = MarshAmbientPlanner.Plan(layout, tuning).LilyPads;
                for (int i = 0; i < pads.Count; i++)
                {
                    MarshLilyPad pad = pads[i];
                    MarshPond pond = layout.Ponds[pad.PondIndex];
                    var centre = new Vector2(pad.Position.x, pad.Position.z);
                    float reach = MarshAmbientPlanner.ShoreClearance(pond) - tuning.LilyPadShoreGap;
                    Assert.LessOrEqual((centre - pond.Center).magnitude + pad.Radius, reach + Tolerance, $"seed {seed} pad {i} reaches the shore");
                    Assert.IsTrue(InsidePolygon(pond.Outline, centre), $"seed {seed} pad {i} is off the water");
                    Assert.That(pad.Radius, Is.InRange(tuning.LilyPadSizeMin - Tolerance, tuning.LilyPadSizeMax + Tolerance));
                    float water = MarshLayoutQueries.WaterLevel(layout, pond);
                    Assert.That(pad.Position.y, Is.InRange(water, water + 0.2f), $"seed {seed} pad {i} height");

                    for (int j = i + 1; j < pads.Count; j++)
                    {
                        if (pads[j].PondIndex != pad.PondIndex) continue;
                        float d = Vector2.Distance(centre, new Vector2(pads[j].Position.x, pads[j].Position.z));
                        Assert.GreaterOrEqual(d, pad.Radius + pads[j].Radius - Tolerance, $"seed {seed} pads {i} and {j} overlap");
                    }
                }
            }
        }

        [Test]
        public void NoCoverageMeansNoLilyPads()
        {
            Assert.AreEqual(0, Plan(42, new MarshAmbientTuning { LilyPadCoverage = 0f }).LilyPads.Count);
        }

        [Test]
        public void MoreCoverageMeansMorePads()
        {
            int few = Plan(42, new MarshAmbientTuning { LilyPadCoverage = 0.05f }).LilyPads.Count;
            int many = Plan(42, new MarshAmbientTuning { LilyPadCoverage = 0.35f }).LilyPads.Count;
            Assert.Greater(many, few);
        }

        // ---------- Fireflies, gnats, glow ----------

        [Test]
        public void SwarmsHangInsideTheMarshAboveTheGroundAndWater()
        {
            foreach (int seed in Seeds)
            {
                MarshLayout layout = Generate(seed);
                MarshAmbientLayout ambient = MarshAmbientPlanner.Plan(layout, new MarshAmbientTuning());
                Assert.AreEqual(layout.Ponds.Count + layout.ReedBeds.Count, ambient.Fireflies.Count, "one swarm per pond and reed bed");
                Assert.AreEqual(layout.Ponds.Count + layout.ReedBeds.Count, ambient.FlySwarms.Count, "one gnat cloud per pond and reed bed");
                foreach (MarshAmbientSpot spot in Concat(ambient.Fireflies, ambient.FlySwarms))
                {
                    var p = new Vector2(spot.Position.x, spot.Position.z);
                    Assert.IsTrue(Contains(layout.PlayableBounds, p), $"seed {seed} swarm outside the marsh at {p}");
                    Assert.Greater(spot.Position.y, MarshLayoutQueries.GroundAt(layout, p) + 0.5f, $"seed {seed} swarm in the ground");
                }
            }
        }

        [Test]
        public void GnatCloudsOverTheWaterComeFirst()
        {
            foreach (int seed in Seeds)
            {
                MarshLayout layout = Generate(seed);
                IReadOnlyList<MarshAmbientSpot> swarms = MarshAmbientPlanner.Plan(layout, new MarshAmbientTuning()).FlySwarms;
                for (int i = 0; i < layout.Ponds.Count; i++)
                {
                    var p = new Vector2(swarms[i].Position.x, swarms[i].Position.z);
                    Assert.IsTrue(NearAnyPond(layout, p), $"seed {seed} swarm {i} is not over a pond");
                }
            }
        }

        [Test]
        public void GlowGrowsOnLogsAndDryGroundNeverInPonds()
        {
            foreach (int seed in Seeds)
            {
                MarshLayout layout = Generate(seed);
                IReadOnlyList<MarshGlowSpot> glow = MarshAmbientPlanner.Plan(layout, new MarshAmbientTuning()).Glow;
                int logs = 0;
                foreach (MarshObstacle o in layout.Obstacles)
                    if (o.Kind == MarshObstacleKind.Log) logs++;
                Assert.GreaterOrEqual(glow.Count, logs, $"seed {seed}: every log grows fungus");

                for (int i = 0; i < glow.Count; i++)
                {
                    var p = new Vector2(glow[i].Position.x, glow[i].Position.z);
                    float ground = MarshLayoutQueries.GroundAt(layout, p);
                    if (i < logs)
                    {
                        Assert.AreEqual(MarshGlowKind.Fungus, glow[i].Kind);
                        Assert.Greater(glow[i].Position.y, ground + 0.2f, $"seed {seed} log fungus {i} sits on the log");
                        continue;
                    }
                    Assert.AreEqual(ground, glow[i].Position.y, Tolerance, $"seed {seed} glow {i} on the ground");
                    foreach (MarshPond pond in layout.Ponds)
                        Assert.GreaterOrEqual(Vector2.Distance(p, pond.Center), pond.OuterRadius, $"seed {seed} glow {i} in a pond");
                }
            }
        }

        // ---------- Sunbeams ----------

        [Test]
        public void SunbeamsLandPastTheBiggestReedBedsAwayFromTheSun()
        {
            var tuning = new MarshAmbientTuning();
            Vector2 away = MarshAmbientPlanner.MiddayAwayFromSun;
            foreach (int seed in Seeds)
            {
                MarshLayout layout = Generate(seed);
                IReadOnlyList<MarshAmbientSpot> beams = MarshAmbientPlanner.Plan(layout, tuning).Sunbeams;
                Assert.LessOrEqual(beams.Count, tuning.SunbeamCount);
                int fromReeds = Mathf.Min(layout.ReedBeds.Count, tuning.SunbeamCount);
                Assert.GreaterOrEqual(beams.Count, fromReeds);
                var beds = new List<MarshReedBed>(layout.ReedBeds);
                beds.Sort((x, y) => y.Radius.CompareTo(x.Radius));
                for (int i = 0; i < fromReeds; i++)
                {
                    var foot = new Vector2(beams[i].Position.x, beams[i].Position.z);
                    Assert.AreEqual(beds[i].Radius + tuning.SunbeamReedGap, Vector2.Dot(foot - beds[i].Center, away), 1e-2f,
                        $"seed {seed} beam {i} lands just past reed bed {i} on the side away from the sun");
                }
            }
        }

        [Test]
        public void MiddaySunStreamsThroughTheReedsAtEveryReedBeam()
        {
            Vector3 towardSun = -(Quaternion.Euler(52f, -30f, 0f) * Vector3.forward);
            var tuning = new MarshAmbientTuning();
            foreach (int seed in Seeds)
            {
                MarshLayout layout = Generate(seed);
                MarshAmbientLayout ambient = MarshAmbientPlanner.Plan(layout, tuning);
                int fromReeds = Mathf.Min(layout.ReedBeds.Count, tuning.SunbeamCount);
                for (int i = 0; i < fromReeds; i++)
                {
                    float canopy = SunRayRules.CanopyOcclusion(ambient.Sunbeams[i].Position, towardSun, ambient.SunOccluders);
                    Assert.Greater(canopy, 0.5f, $"seed {seed} beam {i}");
                }
            }
        }

        [Test]
        public void SunbeamCountIsRespected()
        {
            Assert.AreEqual(0, Plan(7, new MarshAmbientTuning { SunbeamCount = 0 }).Sunbeams.Count);
            Assert.LessOrEqual(Plan(7, new MarshAmbientTuning { SunbeamCount = 2 }).Sunbeams.Count, 2);
        }

        [Test]
        public void ShoreClearanceIsTheNearestShoreline()
        {
            var square = new MarshPond(Vector2.zero, 2f, 2.9f,
                new[] { new Vector2(2f, -2f), new Vector2(2f, 2f), new Vector2(-2f, 2f), new Vector2(-2f, -2f) });
            Assert.AreEqual(2f, MarshAmbientPlanner.ShoreClearance(square), Tolerance);
        }

        // ---------- Helpers ----------

        private static void AssertSame(MarshAmbientLayout a, MarshAmbientLayout b, string context)
        {
            Assert.AreEqual(a.LilyPads.Count, b.LilyPads.Count, context + " pads");
            for (int i = 0; i < a.LilyPads.Count; i++)
            {
                MarshLilyPad x = a.LilyPads[i];
                MarshLilyPad y = b.LilyPads[i];
                Assert.AreEqual(x.PondIndex, y.PondIndex, context);
                Assert.AreEqual(x.Position, y.Position, context);
                Assert.AreEqual(x.Radius, y.Radius, context);
                Assert.AreEqual(x.Yaw, y.Yaw, context);
                Assert.AreEqual(x.IsDark, y.IsDark, context);
                Assert.AreEqual(x.HasFlower, y.HasFlower, context);
            }
            AssertSameSpots(a.Fireflies, b.Fireflies, context + " fireflies");
            AssertSameSpots(a.FlySwarms, b.FlySwarms, context + " swarms");
            AssertSameSpots(a.Sunbeams, b.Sunbeams, context + " beams");
            Assert.AreEqual(a.Glow.Count, b.Glow.Count, context + " glow");
            for (int i = 0; i < a.Glow.Count; i++)
            {
                Assert.AreEqual(a.Glow[i].Position, b.Glow[i].Position, context);
                Assert.AreEqual(a.Glow[i].Kind, b.Glow[i].Kind, context);
            }
            Assert.AreEqual(a.SunOccluders.Count, b.SunOccluders.Count, context + " occluders");
            for (int i = 0; i < a.SunOccluders.Count; i++)
            {
                Assert.AreEqual(a.SunOccluders[i].Center, b.SunOccluders[i].Center, context);
                Assert.AreEqual(a.SunOccluders[i].Radius, b.SunOccluders[i].Radius, context);
                Assert.AreEqual(a.SunOccluders[i].Top, b.SunOccluders[i].Top, context);
            }
        }

        private static void AssertSameSpots(IReadOnlyList<MarshAmbientSpot> a, IReadOnlyList<MarshAmbientSpot> b, string context)
        {
            Assert.AreEqual(a.Count, b.Count, context);
            for (int i = 0; i < a.Count; i++) Assert.AreEqual(a[i].Position, b[i].Position, context);
        }

        private static IEnumerable<MarshAmbientSpot> Concat(IReadOnlyList<MarshAmbientSpot> a, IReadOnlyList<MarshAmbientSpot> b)
        {
            foreach (MarshAmbientSpot s in a) yield return s;
            foreach (MarshAmbientSpot s in b) yield return s;
        }

        private static bool Contains(Rect r, Vector2 p) =>
            p.x >= r.xMin - Tolerance && p.x <= r.xMax + Tolerance && p.y >= r.yMin - Tolerance && p.y <= r.yMax + Tolerance;

        private static bool NearAnyPond(MarshLayout layout, Vector2 p)
        {
            foreach (MarshPond pond in layout.Ponds)
                if (Vector2.Distance(p, pond.Center) <= pond.OuterRadius + Tolerance) return true;
            return false;
        }

        private static bool InsidePolygon(IReadOnlyList<Vector2> polygon, Vector2 p)
        {
            bool inside = false;
            for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
            {
                Vector2 a = polygon[i];
                Vector2 b = polygon[j];
                if ((a.y > p.y) != (b.y > p.y) && p.x < (b.x - a.x) * (p.y - a.y) / (b.y - a.y) + a.x) inside = !inside;
            }
            return inside;
        }
    }
}
