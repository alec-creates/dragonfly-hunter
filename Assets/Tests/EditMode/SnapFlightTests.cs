using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class SnapFlightTests
    {
        private const float Dt = 1f / 60f;
        private const float BasketRadius = 0.9f;
        /// <summary>Half the width of the box a fly keeps to round a hotspot (FlySpawner's hotspotRoamHalfSize).</summary>
        private const float HotspotHalf = 9f;
        private static readonly Vector3 Centre = new Vector3(0f, 4f, 0f);
        private static readonly Vector3 Half = new Vector3(20f, 3f, 20f);

        [TestCase(0.3f, false, 20f)]
        [TestCase(0.4f, false, 20f)]
        [TestCase(0.4f, true, 20f)]
        [TestCase(0.4f, false, HotspotHalf)]
        [TestCase(0.4f, true, HotspotHalf)]
        public void ADashReleasedJustAfterASnapMeetsThePrey(float dashSeconds, bool hunted, float half)
        {
            var area = new Vector3(half, 3f, half);
            var flight = new SnapFlight(8f, 5f, new SeededNpcRandom(9));
            Vector3 position = Centre;
            Vector3 last = Vector3.zero;
            Vector3 predicted = Vector3.zero;
            float landsAt = -1f;
            int dashes = 0;
            for (float now = 0f; now < 60f; now += Dt)
            {
                if (landsAt >= 0f && now >= landsAt)
                {
                    Assert.Less(Vector3.Distance(position, predicted), BasketRadius, "released at " + (landsAt - dashSeconds));
                    landsAt = -1f;
                    dashes++;
                }
                // The hunter hangs behind the prey the whole time, circling it, which must not bend its line between snaps.
                Vector3 hunter = position + new Vector3(Mathf.Cos(now * 3f), 0f, Mathf.Sin(now * 3f)) * 5f;
                Vector3 velocity = flight.Tick(Dt, position, Centre, area, hunted, hunter);
                if (velocity != last && landsAt < 0f)
                {
                    predicted = position + velocity * dashSeconds;
                    landsAt = now + dashSeconds;
                }
                last = velocity;
                position += velocity * Dt;
            }
            Assert.Greater(dashes, 30);
        }

        [TestCase(20f)]
        [TestCase(HotspotHalf)]
        public void ItSnapsOnlyOnTheBeatAndStaysInItsArea(float half)
        {
            var area = new Vector3(half, 3f, half);
            // One course is 14 m long, so from the middle of a hotspot's box it can end outside; the next snap turns it back.
            float slack = Mathf.Max(1f, new Vector2(8f, 5f).magnitude * JukeRhythm.HoldSeconds - half);
            var flight = new SnapFlight(8f, 5f, new SeededNpcRandom(4));
            Vector3 position = Centre;
            Vector3 last = Vector3.zero;
            float changedAt = -JukeRhythm.HoldSeconds;
            for (float now = 0f; now < 120f; now += Dt)
            {
                Vector3 velocity = flight.Tick(Dt, position, Centre, area, false, Vector3.zero);
                if (velocity != last)
                {
                    Assert.AreEqual(JukeRhythm.HoldSeconds, now - changedAt, Dt * 1.5f);
                    changedAt = now;
                }
                last = velocity;
                position += velocity * Dt;
                Assert.LessOrEqual(Mathf.Abs(position.x - Centre.x), area.x + slack);
                Assert.LessOrEqual(Mathf.Abs(position.y - Centre.y), area.y + 0.5f);
                Assert.LessOrEqual(Mathf.Abs(position.z - Centre.z), area.z + slack);
            }
        }

        [Test]
        public void AHunterCloseByTurnsItAwayOnTheNextSnap()
        {
            var flight = new SnapFlight(8f, 5f, new SeededNpcRandom(1));
            Vector3 velocity = flight.Tick(Dt, Centre, Centre, Half, true, Centre + Vector3.left * 3f);
            Assert.Greater(velocity.x, 7f);
        }
    }
}
