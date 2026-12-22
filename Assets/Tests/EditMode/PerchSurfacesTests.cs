using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class PerchSurfacesTests
    {
        private static readonly Vector3 From = new Vector3(0f, 2f, 0f);

        private static List<MarshLilyPad> Pad(float x, float y) =>
            new List<MarshLilyPad> { new MarshLilyPad(0, new Vector3(x, y, 0f), 0.5f, 0f, false, false) };

        [Test]
        public void APadCountsOnlyWithinItsRadius()
        {
            Assert.IsTrue(PerchSurfaces.TryFind(null, Pad(0.4f, 1.5f), null, From, 1.2f, false, default, out Vector3 point));
            Assert.AreEqual(new Vector3(0f, 1.5f, 0f), point);
            Assert.IsFalse(PerchSurfaces.TryFind(null, Pad(0.6f, 1.5f), null, From, 1.2f, false, default, out _));
        }

        [Test]
        public void TheNearestReedTipIsThePerch()
        {
            var tips = new List<Vector3> { new Vector3(0.3f, 1.5f, 0f), new Vector3(0.1f, 1.4f, 0f) };
            Assert.IsTrue(PerchSurfaces.TryFind(null, null, tips, From, 1.2f, false, default, out Vector3 point));
            Assert.AreEqual(tips[1], point);

            var away = new List<Vector3> { new Vector3(0.5f, 1.5f, 0f) };
            Assert.IsFalse(PerchSurfaces.TryFind(null, null, away, From, 1.2f, false, default, out _));
        }

        [Test]
        public void OutOfReachOrAboveIsIgnored()
        {
            Assert.IsFalse(PerchSurfaces.TryFind(null, Pad(0f, 0.5f), null, From, 1.2f, false, default, out _));
            Assert.IsFalse(PerchSurfaces.TryFind(null, Pad(0f, 2.1f), null, From, 1.2f, false, default, out _));
            Assert.IsFalse(PerchSurfaces.TryFind(null, null, null, From, 1.2f, true, Vector3.zero, out _));
        }

        [Test]
        public void TheHighestSurfaceWins()
        {
            var ground = new Vector3(0f, 1f, 0f);
            var tips = new List<Vector3> { new Vector3(0f, 1.8f, 0f) };
            Assert.IsTrue(PerchSurfaces.TryFind(null, Pad(0f, 1.5f), tips, From, 1.2f, true, ground, out Vector3 point));
            Assert.AreEqual(tips[0], point);
        }

        [Test]
        public void NothingToOfferFindsNothing()
        {
            Assert.IsFalse(PerchSurfaces.TryFind(null, null, null, From, 1.2f, false, default, out _));
        }

        [Test]
        public void ThePondBedIsNotAPerchButSolidAboveTheWaterIs()
        {
            MarshLayout layout = MarshGenerator.Generate(42, new MarshGenTuning());
            MarshPond pond = layout.Ponds[0];
            float level = MarshLayoutQueries.WaterLevel(layout, pond);
            var from = new Vector3(pond.Center.x, level + 0.8f, pond.Center.y);
            var bed = new Vector3(pond.Center.x, MarshLayoutQueries.GroundAt(layout, pond.Center), pond.Center.y);
            Assert.IsFalse(PerchSurfaces.TryFind(layout, null, null, from, 20f, true, bed, out _));

            var log = new Vector3(pond.Center.x, level + 0.2f, pond.Center.y);
            Assert.IsTrue(PerchSurfaces.TryFind(layout, null, null, from, 20f, true, log, out Vector3 point));
            Assert.AreEqual(log, point);
        }
    }
}
