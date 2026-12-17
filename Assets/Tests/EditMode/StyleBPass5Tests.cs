using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    /// <summary>
    /// Style B pass 5: broad leaves clear out of a close chase camera's line of sight, bank nectar flowers stay low so the
    /// view across a pond is open, and the day grade's saturation and exposure are pulled toward the concepts.
    /// </summary>
    public class StyleBPass5Tests
    {
        private static MarshLayout Generate(int seed) => MarshGenerator.Generate(seed, new MarshGenTuning());

        [Test]
        public void BankNectarFlowersStayLowAndFarOnesKeepTheirHeight()
        {
            MarshLayout layout = Generate(4242);
            Assert.Greater(layout.Ponds.Count, 0);
            MarshPond pond = layout.Ponds[0];
            Vector2 dir = Vector2.right;
            float shore = MarshLayoutQueries.ShoreDistance(pond, dir);
            Vector2 onBank = pond.Center + dir * (shore + 1.5f);
            if (MarshLayoutQueries.NearestShoreDistance(layout, onBank) < 4f)
                Assert.LessOrEqual(MarshLayoutQueries.NectarFlowerHeight(layout, onBank, 1f, false), MarshLayoutQueries.BankFlowerMaxHeight + 1e-4f,
                    "a tall flower on the bank would wall off the pond");
            Assert.AreEqual(0f, MarshLayoutQueries.NearestShoreDistance(layout, pond.Center), 1e-4f, "in the water");

            // Far from every pond the full 0.8 to 2.4 m range is kept.
            Vector2 far = Vector2.zero;
            float best = -1f;
            Rect b = layout.Bounds;
            for (int x = 0; x <= 10; x++)
            for (int y = 0; y <= 10; y++)
            {
                var p = new Vector2(Mathf.Lerp(b.xMin, b.xMax, x / 10f), Mathf.Lerp(b.yMin, b.yMax, y / 10f));
                float d = MarshLayoutQueries.NearestShoreDistance(layout, p);
                if (d > best) { best = d; far = p; }
            }
            Assume.That(best, Is.GreaterThan(MarshLayoutQueries.BankFlowerClearDistance));
            Assert.AreEqual(2.4f, MarshLayoutQueries.NectarFlowerHeight(layout, far, 1f, false), 1e-4f);
            Assert.AreEqual(0.8f, MarshLayoutQueries.NectarFlowerHeight(layout, far, 0f, false), 1e-4f);
            Assert.AreEqual(1.4f, MarshLayoutQueries.NectarFlowerHeight(layout, far, 1f, true), 1e-4f, "the rare bloom keeps its own range");
        }

        [Test]
        public void BroadLeafMaterialsClearTheLineOfSightAndReedsDoNot()
        {
            Shader wind = Shader.Find("DragonflyHunter/WindFoliage");
            Assert.IsNotNull(wind);
            var m = new Material(wind);
            try
            {
                Assert.IsTrue(m.HasProperty(MarshLook.ClearSightId));
                Assert.AreEqual(0f, m.GetFloat(MarshLook.ClearSightId), "reeds part by bending, they are not hidden");
                MarshLook.MarkBroadLeaf(m);
                Assert.AreEqual(1f, m.GetFloat(MarshLook.ClearSightId));
                MarshLook.MarkBroadLeaf(null);
            }
            finally { Object.DestroyImmediate(m); }

            MarshLook look = MarshLook.Load();
            Assert.IsNotNull(look);
            foreach (Material broad in new[] { look.SkunkCabbage, look.Arrowhead, look.FernFrond })
            {
                Assert.IsNotNull(broad);
                Assert.AreEqual(1f, broad.GetFloat(MarshLook.ClearSightId), broad.name + " is a broad leaf");
            }
            foreach (Material reed in look.Reeds) Assert.AreEqual(0f, reed.GetFloat(MarshLook.ClearSightId), reed.name);
        }

        [Test]
        public void MantisCameraPartsAWiderCorridorAtTheLens()
        {
            ChaseRig rig = MantisCameraTuning.Default.Rig(1f);
            Vector2 part = rig.ReedPart(2.6f);
            Assert.GreaterOrEqual(part.x, 1.2f, "the blades right by the lens clear further");
            Assert.Less(part.x, 2.6f, "still a corridor, not the whole view");
        }

        [Test]
        public void DayGradeSaturationAndExposureMovedTowardTheConcepts()
        {
            MarshPalette fresh = ScriptableObject.CreateInstance<MarshPalette>();
            try
            {
                foreach (MarshPalette palette in new[] { MarshPalette.Load(), fresh })
                {
                    Assert.That(palette.day.grade.saturation, Is.InRange(-45f, -32f), "day colour pulled back toward the concepts");
                    Assert.That(palette.day.grade.exposure, Is.InRange(-0.3f, 0.1f), "day brightened toward 0.27");
                    Assert.That(palette.night.grade.exposure, Is.InRange(0f, 0.4f), "night lifted a touch");
                    Assert.Less(palette.sunset.grade.saturation, palette.day.grade.saturation);
                }
            }
            finally { Object.DestroyImmediate(fresh); }
        }
    }
}
