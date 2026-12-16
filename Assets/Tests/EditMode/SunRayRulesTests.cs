using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class SunRayRulesTests
    {
        private static readonly SunRayTuning Rays = new SunRayTuning();
        // Midday sun: 52 degrees up, from the south-west of the marsh.
        private static readonly Vector3 TowardSun = -(Quaternion.Euler(52f, -30f, 0f) * Vector3.forward);

        private static MarshSunOccluder[] ReedsTowardSun(float distance, float top = 2.6f)
        {
            var dir = new Vector2(TowardSun.x, TowardSun.z).normalized;
            return new[] { new MarshSunOccluder(dir * distance, 2f, top) };
        }

        [Test]
        public void ClearOpenSkyGivesNoBeams()
        {
            Assert.AreEqual(0f, SunRayRules.Intensity(0f, 0.75f, 0f, 0f, Rays), 1e-5f);
            Assert.AreEqual(0f, SunRayRules.Intensity(Rays.ClearSkyCover, 0.75f, 0f, 0f, Rays), 1e-5f);
        }

        [Test]
        public void BrokenCloudGivesBeams()
        {
            Assert.Greater(SunRayRules.Intensity(0.45f, 0.75f, 0f, 0f, Rays), 0.3f);
        }

        [Test]
        public void ReedsInAClearSkyGiveFullBeams()
        {
            Assert.AreEqual(1f, SunRayRules.Intensity(0f, 0.75f, 1f, 0f, Rays), 1e-5f);
        }

        [Test]
        public void ThickOvercastHidesTheSun()
        {
            Assert.AreEqual(0f, SunRayRules.Intensity(1f, 1f, 1f, 1f, Rays), 1e-5f);
            Assert.Less(SunRayRules.Intensity(0.95f, 1f, 1f, 0f, Rays), SunRayRules.Intensity(0.5f, 1f, 1f, 0f, Rays));
        }

        [Test]
        public void IntensityGrowsWithWhatTheLightPassesThrough()
        {
            float none = SunRayRules.Intensity(0.3f, 0.75f, 0f, 0f, Rays);
            float some = SunRayRules.Intensity(0.3f, 0.75f, 0.5f, 0f, Rays);
            float full = SunRayRules.Intensity(0.3f, 0.75f, 1f, 0f, Rays);
            Assert.Less(none, some);
            Assert.Less(some, full);
        }

        [Test]
        public void ReedsBetweenTheFootAndTheSunOcclude()
        {
            Assert.AreEqual(1f, SunRayRules.CanopyOcclusion(Vector3.zero, TowardSun, ReedsTowardSun(2.5f)), 1e-4f);
        }

        [Test]
        public void ReedsBehindTheFootDoNot()
        {
            Assert.AreEqual(0f, SunRayRules.CanopyOcclusion(Vector3.zero, TowardSun, ReedsTowardSun(-4f)), 1e-4f);
        }

        [Test]
        public void ReedsTooFarForTheirHeightDoNot()
        {
            // At 52 degrees the ray climbs 1.28 m per metre: 20 m out it is far over 2.6 m reeds.
            Assert.AreEqual(0f, SunRayRules.CanopyOcclusion(Vector3.zero, TowardSun, ReedsTowardSun(20f)), 1e-4f);
        }

        [Test]
        public void ReedsToOneSideDoNot()
        {
            var dir = new Vector2(TowardSun.x, TowardSun.z).normalized;
            var side = new Vector2(-dir.y, dir.x);
            var occluders = new[] { new MarshSunOccluder(dir * 2.5f + side * 5f, 2f, 2.6f) };
            Assert.AreEqual(0f, SunRayRules.CanopyOcclusion(Vector3.zero, TowardSun, occluders), 1e-4f);
        }

        [Test]
        public void NoSunNoOcclusion()
        {
            Assert.AreEqual(0f, SunRayRules.CanopyOcclusion(Vector3.zero, new Vector3(0.6f, -0.2f, 0.7f).normalized, ReedsTowardSun(2.5f)));
            Assert.AreEqual(0f, SunRayRules.CanopyOcclusion(Vector3.zero, TowardSun, null));
        }

        [Test]
        public void LowSunStreamsThroughTheTreeline()
        {
            Assert.AreEqual(1f, SunRayRules.TreelineOcclusion(3f, 4.5f, 10f), 1e-5f);
            Assert.AreEqual(0f, SunRayRules.TreelineOcclusion(52f, 4.5f, 10f), 1e-5f);
            Assert.AreEqual(0f, SunRayRules.TreelineOcclusion(-5f, 4.5f, 10f), 1e-5f);
            Assert.AreEqual(0f, SunRayRules.TreelineOcclusion(3f, 0f, 10f), 1e-5f);
        }

        [Test]
        public void TreelineTopIsTheTallestTreeLayer()
        {
            var sky = ScriptableObject.CreateInstance<MarshSkySettings>();
            try
            {
                Assert.AreEqual(4.5f, SunRayRules.TreelineTop(sky), 1e-5f);
                sky.horizonEnabled = false;
                Assert.AreEqual(0f, SunRayRules.TreelineTop(sky));
            }
            finally
            {
                Object.DestroyImmediate(sky);
            }
        }

        [Test]
        public void BeamsNeverLieFlatterThanTheMinimum()
        {
            Vector3 low = SunRayRules.BeamAxis(new Vector3(1f, 0.05f, 0f).normalized, 28f);
            Assert.AreEqual(28f, Mathf.Asin(low.y) * Mathf.Rad2Deg, 1e-3f);
            Assert.AreEqual(1f, low.magnitude, 1e-4f);
            Vector3 high = SunRayRules.BeamAxis(TowardSun, 28f);
            Assert.AreEqual(TowardSun.x, high.x, 1e-4f);
            Assert.AreEqual(TowardSun.y, high.y, 1e-4f);
            Assert.AreEqual(Vector3.up, SunRayRules.BeamAxis(Vector3.up, 28f));
        }

        [Test]
        public void ReedSwayStaysGentle()
        {
            for (float t = 0f; t < 60f; t += 0.37f)
                Assert.That(ReedBreeze.Sway(t, 0.18f, 0.12f, 11f), Is.InRange(0.18f, 0.30f + 1e-5f));
        }
    }
}
