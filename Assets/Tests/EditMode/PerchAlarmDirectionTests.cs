using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class PerchAlarmDirectionTests
    {
        [TestCase(0f, 0f, 1f, 0f)]
        [TestCase(0f, 1f, 0f, 90f)]
        [TestCase(0f, -1f, 0f, -90f)]
        [TestCase(90f, 1f, 0f, 0f)]
        [TestCase(350f, 0f, 1f, 10f)]
        public void TheBearingIsMeasuredFromWhereThePlayerLooks(float yaw, float x, float z, float expected) =>
            Assert.AreEqual(expected, PerchAlarm.Bearing(yaw, new Vector3(x, 5f, z), false), 0.01f);

        [Test]
        public void AHiddenThreatGivesAwayOnlyARoughDirection()
        {
            Vector3 to = Quaternion.Euler(0f, 60f, 0f) * Vector3.forward;
            Assert.AreEqual(60f, PerchAlarm.Bearing(0f, to, false), 0.01f);
            Assert.AreEqual(45f, PerchAlarm.Bearing(0f, to, true), 0.01f);
        }

        [Test]
        public void AnotherPlayerWorriesMoreUpClose()
        {
            Assert.AreEqual(0f, PerchAlarm.Player(PerchAlarm.PlayerRange + 1f));
            Assert.AreEqual(0f, PerchAlarm.Player(float.NaN));
            Assert.Greater(PerchAlarm.Player(10f), 0f);
            Assert.Greater(PerchAlarm.Player(3f), PerchAlarm.Player(10f));
            Assert.Less(PerchAlarm.Player(3f), PerchAlarm.Striking);
        }
    }
}
