using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class BugVisibilityTests
    {
        [Test]
        public void APlainBugInDryWeatherIsFullyVisible()
        {
            Assert.AreEqual(1f, BugVisibility.Combine(1f, VisibilityFactors.Open));
            Assert.AreEqual(1f, BugVisibility.Combine(0f, WeatherEffectTuning.Default, VisibilityFactors.Open), 1e-5f);
        }

        [Test]
        public void TheTermsMultiply()
        {
            // Rain 0.8 x camouflage 0.9 x parts 1.1 x stillness (1 - 0.5 * 0.4).
            var factors = new VisibilityFactors(0.9f, 1.1f, 0.4f, 0.5f);
            Assert.AreEqual(0.8f * 0.9f * 1.1f * 0.8f, BugVisibility.Combine(0.8f, factors), 1e-5f);
        }

        [Test]
        public void RainUsesTheWeatherVisibilityCurve()
        {
            WeatherEffectTuning weather = WeatherEffectTuning.Default;
            float expected = WeatherEffects.VisibilityMultiplier(1f, weather);
            Assert.AreEqual(expected, BugVisibility.Combine(1f, weather, VisibilityFactors.Open), 1e-5f);
            Assert.Less(expected, 1f);
        }

        [Test]
        public void NothingIsEverFullyInvisible()
        {
            var hidden = new VisibilityFactors(0f, 0.2f, 1f, 1f);
            Assert.AreEqual(BugVisibility.Floor, BugVisibility.Combine(0.5f, hidden));
            Assert.AreEqual(BugVisibility.Floor, BugVisibility.Combine(1f, VisibilityFactors.Open.InCover(true)));
            Assert.Greater(BugVisibility.Floor, 0f);
        }

        [Test]
        public void CoverOnlyAppliesWhenCovered()
        {
            var factors = new VisibilityFactors(1f, 0.9f, 0f, 0f);
            Assert.AreEqual(factors.Camouflage, factors.InCover(false).Camouflage);
            Assert.AreEqual(BugVisibility.InCover, factors.InCover(true).Camouflage);
        }

        [Test]
        public void BadInputsFallBackToSafeValues()
        {
            var factors = new VisibilityFactors(float.NaN, float.NaN, float.NaN, float.NaN);
            Assert.AreEqual(1f, factors.Camouflage);
            Assert.AreEqual(1f, factors.Parts);
            Assert.AreEqual(0f, factors.Stillness);
            Assert.AreEqual(1f, BugVisibility.Combine(float.NaN, factors));

            var clamped = new VisibilityFactors(2f, -1f, 3f, -2f);
            Assert.AreEqual(1f, clamped.Camouflage);
            Assert.AreEqual(1f, clamped.Parts);
            Assert.AreEqual(1f, clamped.Stillness);
            Assert.AreEqual(0f, clamped.StillnessReduction);
        }

        [Test]
        public void SpotRangeScalesAndRespectsTheFloor()
        {
            Assert.AreEqual(12f, BugVisibility.SpotRange(24f, 0.5f), 1e-5f);
            Assert.AreEqual(24f * BugVisibility.Floor, BugVisibility.SpotRange(24f, 0f), 1e-5f);
            Assert.AreEqual(0f, BugVisibility.SpotRange(-1f, 1f));
        }

        [Test]
        public void MantisCamouflageReportsThroughTheSameFunction()
        {
            var camo = new MantisCamouflage(MantisCamouflageTuning.Default, null);
            camo.Tick(5f, 0f, false, false);
            Assert.IsTrue(camo.IsFullyCamouflaged);

            VisibilityFactors factors = camo.SightFactors;
            Assert.AreEqual(1f, factors.Stillness);
            Assert.AreEqual(MantisCamouflageTuning.Default.VisibilityReduction, factors.StillnessReduction);
            Assert.AreEqual(BugVisibility.Combine(1f, factors), camo.Visibility, 1e-6f);
            Assert.AreEqual(1f - MantisCamouflageTuning.Default.VisibilityReduction, camo.Visibility, 1e-5f);

            // Rain and cover stack on top, down to the floor.
            Assert.AreEqual(BugVisibility.Floor, BugVisibility.Combine(0.5f, factors.InCover(true)));
        }
    }
}
