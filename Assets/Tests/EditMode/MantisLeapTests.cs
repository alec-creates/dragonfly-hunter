using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    /// <summary>A pounce seen from another machine, which only knows that it began and how fast the body rises or falls.</summary>
    public class MantisLeapTests
    {
        [Test]
        public void APounceCompressesStretchesThroughItsTopAndSquashesOnlyWhenItLands()
        {
            const float Dt = 1f / 60f;
            const float Rise = 8f;
            const float Gravity = 26f;
            const float FlightSeconds = 2f * Rise / Gravity;
            var flight = new MantisFlightGuess();
            var leap = new MantisLeap();

            Step(flight, leap, true, 0f, Dt);
            Assert.Greater(leap.Squash, leap.Extend, "It compresses before it stretches.");
            // The news arrives before the body, which is shown a little late, leaves the ground.
            for (float t = 0f; t < 0.15f; t += Dt) Step(flight, leap, true, 0f, Dt);
            Assert.IsTrue(flight.IsAirborne);

            for (float t = 0f; t < FlightSeconds; t += Dt)
            {
                Step(flight, leap, true, Rise - Gravity * t, Dt);
                Assert.IsTrue(flight.IsAirborne, "Level at the top of the leap is not a landing.");
            }
            Assert.AreEqual(1f, leap.Extend, 1e-4f);
            Assert.AreEqual(0f, leap.Squash, 1e-4f);

            for (int i = 0; i < 4; i++) Step(flight, leap, false, 0f, Dt);
            Assert.IsFalse(flight.IsAirborne);
            Assert.Greater(leap.Squash, 0.5f);

            for (float t = 0f; t < MantisLeap.LandSeconds + 3f * Dt; t += Dt) Step(flight, leap, false, 0f, Dt);
            Assert.AreEqual(0f, leap.Squash, 1e-4f);
            Assert.AreEqual(0f, leap.Extend, 1e-4f);
        }

        [TestCase(-3f, false, false, TestName = "AMantisThatLandsRunningDownhillHasLanded")]
        [TestCase(3f, false, false, TestName = "AMantisThatLandsRunningUphillHasLanded")]
        [TestCase(-2f, true, true, TestName = "AGlidingMantisIsStillInTheAir")]
        public void ASteadyClimbOrSinkAfterTheFallIsOnlyFlightInAGlide(float climb, bool gliding, bool airborne)
        {
            const float Dt = 1f / 60f;
            var flight = new MantisFlightGuess();
            for (float up = 8f; up > -8f; up -= 26f * Dt) flight.Tick(true, false, up, Dt);
            Assert.IsTrue(flight.IsAirborne);
            for (float t = 0f; t < 0.5f; t += Dt) flight.Tick(false, gliding, climb, Dt);
            Assert.AreEqual(airborne, flight.IsAirborne);
        }

        private static void Step(MantisFlightGuess flight, MantisLeap leap, bool pouncing, float climb, float deltaTime)
        {
            flight.Tick(pouncing, false, climb, deltaTime);
            leap.Tick(pouncing, flight.IsAirborne, deltaTime);
        }
    }
}
