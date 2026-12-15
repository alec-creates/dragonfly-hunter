using System;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class DustBurstTests
    {
        [Test]
        public void CloudHoldsItsRadiusForItsLifetime()
        {
            var cloud = new DustCloud(new Vector3(1f, 2f, 3f), 3.5f, 2.5f, 10, 0);
            Assert.IsTrue(cloud.Contains(new Vector3(1f, 2f, 3f)));
            Assert.IsTrue(cloud.Contains(new Vector3(4.4f, 2f, 3f)));
            Assert.IsFalse(cloud.Contains(new Vector3(4.6f, 2f, 3f)));

            cloud.Tick(2.4f);
            Assert.IsTrue(cloud.IsActive);
            cloud.Tick(0.2f);
            Assert.IsFalse(cloud.IsActive);
            Assert.IsFalse(cloud.Contains(new Vector3(1f, 2f, 3f)), "A settled cloud dusts nobody.");
        }

        [Test]
        public void CloudSparesItsMothAndItsFamily()
        {
            var cloud = new DustCloud(Vector3.zero, 3f, 2f, 10, 7);
            Assert.IsFalse(cloud.Affects(10, 99), "The moth that released it.");
            Assert.IsFalse(cloud.Affects(11, 7), "Same lineage.");
            Assert.IsTrue(cloud.Affects(11, 8));
            Assert.IsTrue(cloud.Affects(11, 0));

            var arena = new DustCloud(Vector3.zero, 3f, 2f, 10, 0);
            Assert.IsTrue(arena.Affects(11, 0), "No family (Arena, NPCs): lineage 0 shields nobody.");
        }

        [Test]
        public void CloudRejectsBadSizes()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new DustCloud(Vector3.zero, 0f, 2f, 1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new DustCloud(Vector3.zero, 3f, -1f, 1, 0));
            Assert.Throws<ArgumentOutOfRangeException>(() => new DustCloud(Vector3.zero, float.NaN, 2f, 1, 0));
        }

        [Test]
        public void ExposureIsFullInsideAndFadesAfterLeaving()
        {
            var dust = new DustExposure();
            Assert.AreEqual(0f, dust.Strength);
            Assert.IsFalse(dust.IsDusted);

            dust.Expose(1.2f);
            Assert.AreEqual(1f, dust.Strength);
            dust.Tick(0.6f);
            Assert.AreEqual(0.5f, dust.Strength, 1e-4f);
            dust.Expose(1.2f);
            Assert.AreEqual(1f, dust.Strength, "Staying inside refreshes it.");

            dust.Tick(5f);
            Assert.AreEqual(0f, dust.Strength);
            Assert.IsFalse(dust.IsDusted);
        }

        [Test]
        public void ExposureIgnoresBadInputAndClears()
        {
            var dust = new DustExposure();
            dust.Expose(0f);
            dust.Expose(float.NaN);
            Assert.IsFalse(dust.IsDusted);
            dust.Expose(1f);
            dust.Tick(float.NaN);
            dust.Tick(-1f);
            Assert.AreEqual(1f, dust.Strength);
            dust.Clear();
            Assert.AreEqual(0f, dust.Strength);
        }

        [Test]
        public void SlowScalesWithStrengthAndNeverFreezes()
        {
            Assert.AreEqual(1f, DustExposure.SpeedScale(0f, 0.55f));
            Assert.AreEqual(0.55f, DustExposure.SpeedScale(1f, 0.55f), 1e-4f);
            Assert.AreEqual(0.775f, DustExposure.SpeedScale(0.5f, 0.55f), 1e-4f);
            Assert.AreEqual(0.2f, DustExposure.SpeedScale(1f, 0f), 1e-4f, "Floored at 20%, like stacked part penalties.");
            Assert.AreEqual(1f, DustExposure.SpeedScale(1f, 3f), 1e-4f, "Dust never speeds a bug up.");
        }
    }
}
