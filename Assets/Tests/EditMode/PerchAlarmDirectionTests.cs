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
        public void AMantisGivesAwayOnlyARoughDirection()
        {
            Vector3 to = Quaternion.Euler(0f, 60f, 0f) * Vector3.forward;
            Assert.AreEqual(60f, PerchAlarm.Bearing(0f, to, false), 0.01f);
            Assert.AreEqual(45f, PerchAlarm.Bearing(0f, to, true), 0.01f);
        }

        [Test]
        public void AnotherPlayerWorriesMoreUpClose()
        {
            Assert.AreEqual(0f, PerchAlarm.Player(PerchAlarm.PlayerRange + 1f, 0f));
            Assert.AreEqual(0f, PerchAlarm.Player(float.NaN, PerchAlarm.Close));
            Assert.Greater(PerchAlarm.Player(10f, 0f), 0f);
            Assert.Greater(PerchAlarm.Player(3f, 0f), PerchAlarm.Player(10f, 0f));
            Assert.Less(PerchAlarm.Player(3f, 0f), PerchAlarm.Striking);
        }

        [TestCase(PerchAlarm.PlayerRange)]
        [TestCase(PerchAlarm.PlayerCloseRange)]
        public void HoveringOnALineRaisesTheAlarmOnce(float line)
        {
            float level = PerchAlarm.Player(line + 0.5f, 0f);
            int rises = 0;
            for (int i = 0; i < 10; i++)
            {
                float next = PerchAlarm.Player(line + (i % 2 == 0 ? -0.5f : 0.5f), level);
                if (next > level) rises++;
                level = next;
            }
            Assert.AreEqual(1, rises);
            Assert.Less(PerchAlarm.Player(line + PerchAlarm.PlayerSlack + 0.1f, level), level, "backing off does ease it");
        }
    }
}
