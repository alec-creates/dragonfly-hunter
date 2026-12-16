using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class WeatherLooksTests
    {
        [Test]
        public void SwayPhaseRunsFasterInStrongerWindAndNeverBackwards()
        {
            float calm = WeatherWindSway.AdvancePhase(0f, 0f, 1f);
            float windy = WeatherWindSway.AdvancePhase(0f, 1f, 1f);
            Assert.AreEqual(WeatherWindSway.CalmRate, calm, 1e-5f);
            Assert.AreEqual(WeatherWindSway.WindyRate, windy, 1e-5f);
            Assert.AreEqual(windy, WeatherWindSway.AdvancePhase(0f, 7f, 1f), 1e-5f, "Sway clamps to 1.");
            Assert.AreEqual(2f, WeatherWindSway.AdvancePhase(2f, 0.5f, -1f), "A negative step does not rewind.");
        }

        [Test]
        public void SwayPhaseWrapsWithoutChangingTheWave()
        {
            float start = WeatherWindSway.PhaseWrap - 0.1f;
            float next = WeatherWindSway.AdvancePhase(start, 0f, 1f);
            Assert.Less(next, 1f);
            Assert.AreEqual(Mathf.Sin(start + WeatherWindSway.CalmRate), Mathf.Sin(next), 1e-3f);
        }

        [Test]
        public void OvercastOnlyDarkensAndKeepsAlpha()
        {
            Color tint = new Color(0.62f, 0.66f, 0.72f);
            Color[] skies = { new Color(0.35f, 0.6f, 0.95f, 0.8f), new Color(0.95f, 0.55f, 0.3f), new Color(0.03f, 0.04f, 0.1f) };
            foreach (Color sky in skies)
            {
                Color dim = WeatherSkyTint.Darken(sky, tint, 1f, 1f);
                Assert.Less(dim.grayscale, sky.grayscale);
                Assert.AreEqual(sky.a, dim.a);
                Assert.AreEqual(sky, WeatherSkyTint.Darken(sky, tint, 0f, 1f), "Clear weather leaves it alone.");
                Assert.AreEqual(sky, WeatherSkyTint.Darken(sky, tint, 1f, 0f), "Zero strength leaves it alone.");
            }
        }

        [Test]
        public void OvercastDeepensWithDarkness()
        {
            Color tint = new Color(0.62f, 0.66f, 0.72f);
            Color sky = new Color(0.4f, 0.65f, 0.95f);
            float light = WeatherSkyTint.Darken(sky, tint, 0.3f, 1f).grayscale;
            float heavy = WeatherSkyTint.Darken(sky, tint, 0.9f, 1f).grayscale;
            Assert.Less(heavy, light);
            Assert.Less(light, sky.grayscale);
        }

        [Test]
        public void SkySettingsHookDimsEveryColour()
        {
            var settings = ScriptableObject.CreateInstance<MarshSkySettings>();
            try
            {
                MarshSkySettings.SkyColors clear = settings.ColorsAt(0f);
                MarshSkySettings.SkyColors rainy = settings.Overcast(clear, 1f);
                Assert.Less(rainy.zenith.grayscale, clear.zenith.grayscale);
                Assert.Less(rainy.horizon.grayscale, clear.horizon.grayscale);
                Assert.Less(rainy.cloudLit.grayscale, clear.cloudLit.grayscale);
                MarshSkySettings.SkyColors dry = settings.Overcast(clear, 0f);
                Assert.AreEqual(clear.zenith, dry.zenith);
            }
            finally
            {
                Object.DestroyImmediate(settings);
            }
        }
    }
}
