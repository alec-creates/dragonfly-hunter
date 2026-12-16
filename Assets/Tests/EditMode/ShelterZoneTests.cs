using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class ShelterZoneTests
    {
        private static readonly ShelterZone Fern = new ShelterZone(new Vector3(4f, 2f, -3f), 1.5f, 1.5f);

        [Test]
        public void CoversTheSpaceUnderTheCanopy()
        {
            Assert.IsTrue(Fern.Covers(new Vector3(4f, 1f, -3f)));
            Assert.IsTrue(Fern.Covers(new Vector3(5.4f, 0.6f, -3f)), "Edge of the canopy, bottom of the dry space.");
            Assert.IsTrue(Fern.Covers(new Vector3(4f, 2f, -3f)), "Right at the canopy.");
        }

        [Test]
        public void DoesNotCoverAboveBelowOrBesideIt()
        {
            Assert.IsFalse(Fern.Covers(new Vector3(4f, 2.1f, -3f)), "Above the leaf is in the rain.");
            Assert.IsFalse(Fern.Covers(new Vector3(4f, 0.4f, -3f)), "Below the dry depth.");
            Assert.IsFalse(Fern.Covers(new Vector3(5.2f, 1f, -1.8f)), "Outside the radius diagonally.");
        }

        [Test]
        public void NegativeSizesCoverOnlyTheCanopyPoint()
        {
            var bad = new ShelterZone(Vector3.one, -2f, -1f);
            Assert.AreEqual(0f, bad.Radius);
            Assert.AreEqual(bad.Top, bad.Bottom);
            Assert.IsTrue(bad.Covers(Vector3.one));
            Assert.IsFalse(bad.Covers(new Vector3(1f, 0.9f, 1f)));
        }
    }
}
