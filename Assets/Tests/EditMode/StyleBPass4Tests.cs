using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    /// <summary>Style B pass 4: a dark-olive shadow floor, the three-quarter mantis camera, softer dusk and night glow.</summary>
    public class StyleBPass4Tests
    {
        private readonly List<Object> made = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object o in made) Object.DestroyImmediate(o);
            made.Clear();
        }

        private static IEnumerable<MarshPalette.Grade> AllGrades(MarshPalette p)
        {
            yield return p.day.grade;
            yield return p.sunset.grade;
            yield return p.night.grade;
            yield return p.underwaterGrade;
        }

        [Test]
        public void NoGradeCrushesTheShadowsToBlack()
        {
            foreach (MarshPalette palette in new[] { MarshPalette.Load(), Fresh() })
            {
                foreach (MarshPalette.Grade g in AllGrades(palette))
                {
                    // Pass 4 verification: the haze veils the darks, so a small negative lift plus a gamma curve sets the floor.
                    // Pass 3's -0.04 clipped half of some frames to pure black; stay well short of that.
                    Assert.GreaterOrEqual(g.lift.w, -0.015f, palette.name + ": a strongly negative lift clips the darks to black");
                    Assert.GreaterOrEqual(g.lift.y, g.lift.z, palette.name + ": the shadow floor leans olive, not blue");
                }
                Assert.Less(palette.keyShadowStrength, 0.85f, "shadows softer than the scene's old 0.85");
            }
        }

        [Test]
        public void DuskIsLessSaturatedThanDayAndNotPushedOrange()
        {
            MarshPalette asset = MarshPalette.Load();
            Assert.Less(asset.sunset.grade.saturation, asset.day.grade.saturation, "dusk pulled back below day");
            Assert.LessOrEqual(asset.sunset.grade.temperature, 10f, "warm, but leaving the midtones some olive green");
            Assert.GreaterOrEqual(asset.sunset.grade.gamma.y, asset.sunset.grade.gamma.x, "green midtones held up");
        }

        [Test]
        public void TheNightBeaconIsOnlyAHintAndTheNectarCapsGlowWarm()
        {
            MarshPalette palette = Fresh();
            Assert.Less(palette.GoalBeaconAt(1f).a, palette.GoalBeaconAt(0f).a, "fainter by night than by day");
            Assert.Less(palette.GoalBeaconAt(1f).a, 0.05f);
            Assert.Greater(palette.nectarGlow.r, palette.nectarGlow.g * 2f, "orange, not yellow");
            Assert.Greater(palette.nectarGlow.g, palette.nectarGlow.b, "orange, not red-pink");
            Assert.Greater(MarshPalette.Load().fungusGlow.r, MarshPalette.Load().fungusGlow.g * 2.5f, "the fungus glows deep orange");
        }

        [Test]
        public void TheMantisCameraLooksFromAThreeQuarterRearAngle()
        {
            MantisCameraTuning t = MantisSettings.Load().Camera;
            Assert.That(t.OrbitDegrees, Is.InRange(20f, 50f));
            ChaseRig rig = t.Rig(1f);
            Vector3 cam = rig.Desired(Vector3.zero, Quaternion.identity);
            Assert.Greater(cam.x, 0f, "swung round to the right");
            Assert.Less(cam.z, 0f, "still behind");
            float angle = Mathf.Atan2(cam.x, -cam.z) * Mathf.Rad2Deg;
            Assert.AreEqual(t.OrbitDegrees, angle, 1e-3f);
            Assert.Less(t.DistanceBodyLengths, 2.1f, "closer than pass 3, so the mantis is bigger in frame");
            Assert.AreEqual(0f, MantisCameraTuning.Default.Rig(1f).Desired(Vector3.zero, Quaternion.identity).x - cam.x, 1e-3f,
                "the asset and the defaults agree");
        }

        [Test]
        public void AnUnorbitedRigSitsStraightBehind()
        {
            var rig = new ChaseRig(2f, 0.5f, 3f, 0.3f, 0.2f, 5f, 55f, 0.1f, 0.3f, 0.1f);
            Vector3 cam = rig.Desired(Vector3.zero, Quaternion.identity);
            Assert.AreEqual(0f, cam.x, 1e-5f);
            Assert.AreEqual(-2f, cam.z, 1e-5f);
        }

        private MarshPalette Fresh()
        {
            MarshPalette palette = ScriptableObject.CreateInstance<MarshPalette>();
            palette.name = "defaults";
            made.Add(palette);
            return palette;
        }
    }
}
