using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class CatchSweepTests
    {
        private const float Radius = 0.9f;

        private static Vector3 From(float moved)
        {
            var body = new Vector3(0f, 3f, moved);
            return CatchSweep.From(new Vector3(0f, 3f, 0f), body, body + Vector3.forward * 0.7f, Radius);
        }

        [Test]
        public void SlowFlightChecksOnlyTheBasket() =>
            Assert.AreEqual(new Vector3(0f, 3f, 0.18f + 0.7f), From(0.18f)); // cruising: 9 m/s for 0.02 s

        [TestCase(0.68f)]
        [TestCase(0.92f)]
        [TestCase(1.7f)]
        public void AStrikeChecksBackToWhereTheBasketWas(float moved) =>
            Assert.AreEqual(0f, Vector3.Distance(new Vector3(0f, 3f, 0.7f), From(moved)), 1e-4f);

        [Test, Category("Smoke")]
        public void PreyBehindTheLaunchPointIsNotSweptUp()
        {
            const float flyRadius = 0.3f;
            var behind = new Vector3(0f, 3f, -0.6f);
            Assert.Greater(Vector3.Distance(From(0.68f), behind), Radius + flyRadius);
        }

        [Test]
        public void ARespawnSweepsNothingAlongTheWay() =>
            Assert.AreEqual(new Vector3(0f, 3f, 30f + 0.7f), From(30f));
    }
}
