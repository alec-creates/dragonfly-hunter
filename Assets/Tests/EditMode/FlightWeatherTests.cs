using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class FlightWeatherTests
    {
        private static readonly WeatherEffectTuning Tune = WeatherEffectTuning.Default;

        private static WeatherState Storm(float windSpeed, float rain)
        {
            return new WeatherState(WeatherKind.RainGusts, WeatherKind.RainGusts, 1f, windSpeed,
                new Vector2(0.6f, 0.8f), 0.5f, rain, 0.45f, 1f, 4);
        }

        [Test]
        public void RainSlowsAMothInTheOpenButNotUnderShelter()
        {
            WeatherState storm = Storm(2f, 1f);
            FlightWeather open = FlightWeather.For(storm, SpeciesId.Moth, false, Tune);
            FlightWeather sheltered = FlightWeather.For(storm, SpeciesId.Moth, true, Tune);
            Assert.AreEqual(1f - Tune.MothRainSlow, open.SpeedMultiplier, 1e-5f);
            Assert.AreEqual(1f, sheltered.SpeedMultiplier, 1e-5f);
        }

        [Test]
        public void RainNeverSlowsAMothByMoreThanTheCap()
        {
            var harsh = new WeatherEffectTuning(0.6f, 0.2f, 0.35f, 1.5f, 0.9f, 0.75f, 0.45f, 0.3f, 1.75f);
            FlightWeather open = FlightWeather.For(Storm(2f, 1f), SpeciesId.Moth, false, harsh);
            Assert.GreaterOrEqual(open.SpeedMultiplier, 1f - WeatherEffectTuning.MaxMothRainSlow - 1e-5f);
        }

        [Test]
        public void RainLeavesDragonflySpeedAlone()
        {
            FlightWeather open = FlightWeather.For(Storm(2f, 1f), SpeciesId.Dragonfly, false, Tune);
            Assert.AreEqual(1f, open.SpeedMultiplier);
        }

        [Test]
        public void WindDriftsMothsMoreThanDragonfliesAndShelterDoesNotStopIt()
        {
            WeatherState storm = Storm(2f, 1f);
            FlightWeather moth = FlightWeather.For(storm, SpeciesId.Moth, false, Tune);
            FlightWeather mothSheltered = FlightWeather.For(storm, SpeciesId.Moth, true, Tune);
            FlightWeather dragonfly = FlightWeather.For(storm, SpeciesId.Dragonfly, false, Tune);
            Assert.Greater(moth.Drift.magnitude, dragonfly.Drift.magnitude);
            Assert.Greater(dragonfly.Drift.magnitude, 0f);
            Assert.AreEqual(moth.Drift, mothSheltered.Drift);
            Assert.AreEqual(0f, moth.Drift.y);
        }

        [Test]
        public void DriftIsCappedSoPlayersCanAlwaysOutFlyIt()
        {
            FlightWeather gale = FlightWeather.For(Storm(50f, 1f), SpeciesId.Moth, false, Tune);
            Assert.LessOrEqual(gale.Drift.magnitude, Tune.MaxWindPush + 1e-4f);
        }

        [Test]
        public void CalmChangesNothing()
        {
            Assert.AreEqual(Vector3.zero, FlightWeather.Calm.Drift);
            Assert.AreEqual(1f, FlightWeather.Calm.SpeedMultiplier);
            FlightWeather still = FlightWeather.For(default, SpeciesId.Moth, false, Tune);
            Assert.AreEqual(Vector3.zero, still.Drift);
            Assert.AreEqual(1f, still.SpeedMultiplier);
        }
    }
}
