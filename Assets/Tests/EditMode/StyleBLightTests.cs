using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class StyleBLightTests
    {
        [Test]
        public void TheShaftConeIsFacetedOpenAndNarrowsTowardTheSun()
        {
            Mesh cone = LowPolyMesh.ShaftCone(6, 0.2f);
            try
            {
                Assert.AreEqual(12, cone.triangles.Length / 3, "two triangles a side, no caps");
                Assert.AreEqual(24, cone.vertexCount, "unwelded so every face is flat");
                Assert.AreEqual(-0.5f, cone.bounds.min.y, 1e-4f);
                Assert.AreEqual(0.5f, cone.bounds.max.y, 1e-4f);
                Assert.AreEqual(1f, cone.bounds.size.x, 0.05f, "radius 0.5 at the foot");
                Vector3[] v = cone.vertices;
                Vector2[] uv = cone.uv;
                Vector3[] n = cone.normals;
                for (int i = 0; i < v.Length; i++)
                {
                    float radius = new Vector2(v[i].x, v[i].z).magnitude;
                    if (v[i].y > 0f)
                    {
                        Assert.AreEqual(0.2f, radius, 1e-4f);
                        Assert.AreEqual(1f, uv[i].y, 1e-5f, "v is 1 at the top");
                    }
                    else
                    {
                        Assert.AreEqual(0.5f, radius, 1e-4f);
                        Assert.AreEqual(0f, uv[i].y, 1e-5f, "v is 0 at the foot");
                    }
                    Assert.Greater(Vector3.Dot(n[i], new Vector3(v[i].x, 0f, v[i].z)), 0f, "normals face out");
                }
            }
            finally
            {
                Object.DestroyImmediate(cone);
            }
        }

        [Test]
        public void TheShaftConeClampsItsInputs()
        {
            Mesh cone = LowPolyMesh.ShaftCone(1, 5f);
            try
            {
                Assert.AreEqual(6, cone.triangles.Length / 3, "at least three sides");
                foreach (Vector3 v in cone.vertices)
                    Assert.LessOrEqual(new Vector2(v.x, v.z).magnitude, 0.5f + 1e-4f, "the top never outgrows the foot");
            }
            finally
            {
                Object.DestroyImmediate(cone);
            }
        }

        [Test]
        public void BeamsShowMostLookingIntoTheSunAndFadeAwayFromIt()
        {
            Vector3 sun = new Vector3(0f, 0.5f, 1f).normalized;
            Assert.AreEqual(1f, LightShafts.ViewFade(sun, sun, 0.3f), 1e-4f);
            Assert.AreEqual(0.3f, LightShafts.ViewFade(-sun, sun, 0.3f), 1e-4f);
            float side = LightShafts.ViewFade(Vector3.right, sun, 0.3f);
            Assert.That(side, Is.InRange(0.3f, 1f));
            Assert.Less(LightShafts.ViewFade(-Vector3.forward, sun, 0.3f), LightShafts.ViewFade(Vector3.forward, sun, 0.3f));
            Assert.AreEqual(1f, LightShafts.ViewFade(-sun, sun, 2f), 1e-4f, "away is clamped to 1");
        }

        [Test]
        public void PondRipplesDimWithTheSun()
        {
            Assert.AreEqual(1f, WaterSurface.RippleScale(1.6f, 1.6f, 0.2f), 1e-5f);
            Assert.AreEqual(1f, WaterSurface.RippleScale(3f, 1.6f, 0.2f), 1e-5f, "never brighter than full sun");
            Assert.AreEqual(0.2f, WaterSurface.RippleScale(0f, 1.6f, 0.2f), 1e-5f);
            Assert.AreEqual(0.6f, WaterSurface.RippleScale(0.8f, 1.6f, 0.2f), 1e-5f);
            Assert.Less(WaterSurface.RippleScale(0.42f, 1.6f, 0.2f), 0.5f, "the moon leaves only a faint shimmer");
            Assert.AreEqual(1f, WaterSurface.RippleScale(0.5f, 0f, 0.2f), 1e-5f, "no reference keeps the ripples whole");
        }

        [Test]
        public void TheUnderwaterViewLooksDownFromBehindAtItsPitch()
        {
            Vector3 offset = UnderwaterView.Offset(40f, 10f);
            Assert.AreEqual(10f, offset.magnitude, 1e-4f);
            Assert.AreEqual(0f, offset.x, 1e-6f, "the camera never turns, so controls stay put");
            Assert.Less(offset.z, 0f, "from behind");
            Assert.AreEqual(40f, Mathf.Atan2(offset.y, -offset.z) * Mathf.Rad2Deg, 1e-3f);
            Assert.That(UnderwaterView.DefaultPitch, Is.InRange(10f, 25f), "low, close to side-on");
            Assert.That(UnderwaterView.DefaultDistance, Is.InRange(2f, 5f), "close, so the nymph is big in frame");
            Assert.AreEqual(89f, Mathf.Atan2(UnderwaterView.Offset(120f, 1f).y, -UnderwaterView.Offset(120f, 1f).z) * Mathf.Rad2Deg, 1e-3f);
            Assert.IsTrue(UnderwaterView.IsUnder(-20f));
            Assert.IsFalse(UnderwaterView.IsUnder(0.5f));
        }
    }
}
