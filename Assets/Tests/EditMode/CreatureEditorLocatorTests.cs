using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class CreatureEditorLocatorTests
    {
        [Test]
        public void SurfacePointsMapBackToTheirSpineTAndAngle(
            [Values(SpeciesId.Dragonfly, SpeciesId.Moth, SpeciesId.PrayingMantis)] SpeciesId species)
        {
            BodySpine spine = CreatureTemplate.SpineFor(species);
            float[] ts = { 0.05f, 0.2f, 0.45f, 0.7f, 0.93f };
            float[] angles = { 0f, 37f, 90f, 160f, 200f, 270f, 333f };
            foreach (float t in ts)
            foreach (float a in angles)
            {
                Vector3 point = CreatureBodyMeshBuilder.EvaluateSurface(spine, t, a).Position;
                Assert.IsTrue(CreatureSurfaceLocator.TryLocate(spine, point, out float gotT, out float gotA));
                Vector3 back = CreatureBodyMeshBuilder.EvaluateSurface(spine, gotT, gotA).Position;
                Assert.Less(Vector3.Distance(point, back), 0.002f, $"{species} t={t} a={a} -> t={gotT} a={gotA}");
                Assert.AreEqual(t, gotT, 0.01f, $"{species} t={t} a={a}");
                Assert.AreEqual(0f, Mathf.DeltaAngle(a, gotA), 1f, $"{species} t={t} a={a}");
            }
        }

        [Test]
        public void WorksOnABentBody()
        {
            BodySpine spine = CreatureTemplate.SpineFor(SpeciesId.Dragonfly);
            spine.MovePeg(1, spine.GetPeg(1).Position + new Vector3(0f, 0.35f, 0f));
            spine.MovePeg(7, spine.GetPeg(7).Position + new Vector3(0f, -0.2f, 0.1f));
            spine.ResizePeg(5, 0.3f, 0.08f);
            for (float t = 0.1f; t < 0.95f; t += 0.17f)
            for (float a = 10f; a < 360f; a += 55f)
            {
                Vector3 point = CreatureBodyMeshBuilder.EvaluateSurface(spine, t, a).Position;
                Assert.IsTrue(CreatureSurfaceLocator.TryLocate(spine, point, out float gotT, out float gotA));
                Vector3 back = CreatureBodyMeshBuilder.EvaluateSurface(spine, gotT, gotA).Position;
                Assert.Less(Vector3.Distance(point, back), 0.003f, $"t={t} a={a}");
            }
        }

        [Test]
        public void PointsSlightlyInsideTheFacetsStillFindTheRightSpot()
        {
            BodySpine spine = CreatureTemplate.SpineFor(SpeciesId.Moth);
            BodySurfacePoint surface = CreatureBodyMeshBuilder.EvaluateSurface(spine, 0.4f, 120f);
            Vector3 inside = surface.Position - surface.Normal * 0.004f;
            Assert.IsTrue(CreatureSurfaceLocator.TryLocate(spine, inside, out float t, out float a));
            Assert.AreEqual(0.4f, t, 0.03f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(120f, a), 4f);
        }

        [Test]
        public void PointsPastTheTipsSnapToTheTips()
        {
            BodySpine spine = CreatureTemplate.SpineFor(SpeciesId.Dragonfly);
            Vector3 head = spine.GetPeg(spine.PegCount - 1).Position;
            Vector3 tail = spine.GetPeg(0).Position;
            Assert.IsTrue(CreatureSurfaceLocator.TryLocate(spine, head + Vector3.forward * 0.2f, out float t, out _));
            Assert.AreEqual(1f, t, 1e-4f);
            Assert.IsTrue(CreatureSurfaceLocator.TryLocate(spine, tail + Vector3.back * 0.2f, out t, out _));
            Assert.AreEqual(0f, t, 1e-4f);
        }

        [Test]
        public void RightSideIsNinetyAndLeftIsTwoSeventy()
        {
            BodySpine spine = CreatureTemplate.SpineFor(SpeciesId.Dragonfly);
            BodySpineSample s = spine.Sample(0.5f);
            Assert.AreEqual(90f, CreatureSurfaceLocator.AngleAt(s, s.Center + s.Right * s.RadiusX), 0.01f);
            Assert.AreEqual(270f, CreatureSurfaceLocator.AngleAt(s, s.Center - s.Right * s.RadiusX), 0.01f);
            Assert.AreEqual(0f, CreatureSurfaceLocator.AngleAt(s, s.Center + s.Up * s.RadiusY), 0.01f);
            Assert.AreEqual(180f, CreatureSurfaceLocator.AngleAt(s, s.Center - s.Up * s.RadiusY), 0.01f);
        }

        [Test]
        public void BadInputFails()
        {
            Assert.IsFalse(CreatureSurfaceLocator.TryLocate(null, Vector3.zero, out _, out _));
            Assert.IsFalse(CreatureSurfaceLocator.TryLocate(new BodySpine(), Vector3.zero, out _, out _));
            BodySpine spine = CreatureTemplate.SpineFor(SpeciesId.Moth);
            Assert.IsFalse(CreatureSurfaceLocator.TryLocate(spine, new Vector3(float.NaN, 0f, 0f), out float t, out float a));
            Assert.AreEqual(0.5f, t);
            Assert.AreEqual(0f, a);
        }
    }
}
