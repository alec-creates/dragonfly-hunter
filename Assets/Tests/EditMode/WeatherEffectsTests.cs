using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class WeatherEffectsTests
    {
        private static readonly WeatherEffectTuning Tune = WeatherEffectTuning.Default;

        private static WeatherState Wind(float speed, float heading = 0.7f)
        {
            return new WeatherState(WeatherKind.Breezy, WeatherKind.Breezy, 1f, speed,
                new Vector2(Mathf.Cos(heading), Mathf.Sin(heading)), 0f, 0f, 0f, 0.5f, 3);
        }

        [Test]
        public void MothsAreBlownMostThenMantisesThenDragonflies()
        {
            WeatherState wind = Wind(2f);
            float moth = WeatherEffects.WindPush(wind, SpeciesId.Moth, Tune).magnitude;
            float mantis = WeatherEffects.WindPush(wind, SpeciesId.PrayingMantis, Tune).magnitude;
            float dragonfly = WeatherEffects.WindPush(wind, SpeciesId.Dragonfly, Tune).magnitude;
            Assert.Greater(moth, mantis);
            Assert.Greater(mantis, dragonfly);
            Assert.Greater(dragonfly, 0f);
            Assert.AreEqual(2f * Tune.MothWindPush, moth, 1e-4f);
        }

        [Test]
        public void PushPointsDownwindStaysHorizontalAndVanishesWithoutWind()
        {
            WeatherState wind = Wind(2f, 1.1f);
            Vector3 push = WeatherEffects.WindPush(wind, SpeciesId.Moth, Tune);
            Assert.AreEqual(0f, push.y);
            Assert.Greater(Vector3.Dot(push.normalized, wind.Wind.normalized), 0.999f);

            Vector3 none = WeatherEffects.WindPush(Wind(0f), SpeciesId.Moth, Tune);
            Assert.AreEqual(Vector3.zero, none);
        }

        [Test]
        public void PushIsCappedSoPlayersCanOutflyIt()
        {
            WeatherState gale = Wind(100f);
            foreach (SpeciesId species in new[] { SpeciesId.Moth, SpeciesId.PrayingMantis, SpeciesId.Dragonfly })
            {
                Assert.LessOrEqual(WeatherEffects.WindPush(gale, species, Tune).magnitude, Tune.MaxWindPush + 1e-4f);
            }
            Assert.AreEqual(Tune.MaxWindPush, WeatherEffects.WindPush(gale, SpeciesId.Moth, Tune).magnitude, 1e-4f);
        }

        [Test]
        public void RainSlowsOnlyMoths()
        {
            Assert.AreEqual(1f, WeatherEffects.MothSpeedMultiplier(0f, Tune), 1e-5f);
            Assert.AreEqual(1f - Tune.MothRainSlow, WeatherEffects.MothSpeedMultiplier(1f, Tune), 1e-5f);
            Assert.AreEqual(1f - Tune.MothRainSlow, WeatherEffects.MothSpeedMultiplier(5f, Tune), 1e-5f, "Rain clamps.");
            Assert.AreEqual(1f, WeatherEffects.SpeedMultiplier(SpeciesId.Dragonfly, 1f, Tune));
            Assert.AreEqual(1f, WeatherEffects.SpeedMultiplier(SpeciesId.PrayingMantis, 1f, Tune));
            Assert.AreEqual(1f - Tune.MothRainSlow, WeatherEffects.SpeedMultiplier(SpeciesId.Moth, 1f, Tune), 1e-5f);
        }

        [Test]
        public void TuningClampsPreventPunishingValues()
        {
            var harsh = new WeatherEffectTuning(-1f, -1f, -1f, -1f, 0.9f, 0.1f, 2f, 5f, 0.2f);
            Assert.AreEqual(0.35f, harsh.MothRainSlow, 1e-6f);
            Assert.AreEqual(0.5f, harsh.MinVisibility, 1e-6f);
            Assert.AreEqual(0f, harsh.MothWindPush);
            Assert.AreEqual(0f, harsh.MaxWindPush);
            Assert.AreEqual(1f, harsh.ShelterStartRain);
            Assert.LessOrEqual(harsh.ShelterStopRain, harsh.ShelterStartRain);
            Assert.AreEqual(1f, harsh.NectarRefillBoost, "Rain never slows nectar.");
        }

        [Test]
        public void RainDimsVisibilityGently()
        {
            Assert.AreEqual(1f, WeatherEffects.VisibilityMultiplier(0f, Tune), 1e-5f);
            Assert.AreEqual(Tune.MinVisibility, WeatherEffects.VisibilityMultiplier(1f, Tune), 1e-5f);
            Assert.AreEqual((1f + Tune.MinVisibility) * 0.5f, WeatherEffects.VisibilityMultiplier(0.5f, Tune), 1e-5f);
            Assert.GreaterOrEqual(WeatherEffects.VisibilityMultiplier(3f, Tune), 0.5f);
        }

        [Test]
        public void ShelterHasHysteresis()
        {
            float start = Tune.ShelterStartRain;
            float stop = Tune.ShelterStopRain;
            float between = (start + stop) * 0.5f;

            Assert.IsFalse(WeatherEffects.ShouldShelter(start - 0.01f, false, Tune), "Not yet.");
            Assert.IsTrue(WeatherEffects.ShouldShelter(start + 0.01f, false, Tune), "Enter above start.");
            Assert.IsFalse(WeatherEffects.ShouldShelter(between, false, Tune), "The middle does not start sheltering.");
            Assert.IsTrue(WeatherEffects.ShouldShelter(between, true, Tune), "The middle keeps sheltering.");
            Assert.IsFalse(WeatherEffects.ShouldShelter(stop - 0.01f, true, Tune), "Leave below stop.");
            Assert.IsFalse(WeatherEffects.ShouldShelter(0f, true, Tune));
        }

        [Test]
        public void RainRefillsNectarFaster()
        {
            Assert.AreEqual(1f, WeatherEffects.NectarRefillMultiplier(0f, Tune), 1e-5f);
            Assert.AreEqual(Tune.NectarRefillBoost, WeatherEffects.NectarRefillMultiplier(1f, Tune), 1e-5f);
            Assert.Greater(WeatherEffects.NectarRefillMultiplier(0.5f, Tune), 1f);

            Assert.AreEqual(90f, WeatherEffects.ScaleRegrowDelay(90f, 0f, Tune), 1e-4f);
            Assert.AreEqual(90f / Tune.NectarRefillBoost, WeatherEffects.ScaleRegrowDelay(90f, 1f, Tune), 1e-4f);
            Assert.Less(WeatherEffects.ScaleRegrowDelay(90f, 0.5f, Tune), 90f);
        }
    }
}
