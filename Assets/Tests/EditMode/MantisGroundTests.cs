using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    /// <summary>
    /// Regression: in MarshRun the adult mantis floated about 0.8 m up, held at the Arena's fixed floor (y 0) over marsh
    /// ground at y -0.81. The floor must be the ground under the feet wherever there is one.
    /// </summary>
    public class MantisGroundTests
    {
        private const float MarshGroundY = -0.81f;
        private const float ArenaFloor = 0f;

        private readonly List<GameObject> made = new List<GameObject>();
        private readonly RaycastHit[] buffer = new RaycastHit[8];

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in made) Object.DestroyImmediate(go);
            made.Clear();
            Physics.SyncTransforms();
        }

        // A flat slab whose top is at topY, far from the origin so other tests' objects never sit under it.
        private GameObject Slab(float topY, Vector3 at, float size = 10f)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "TestGround";
            go.transform.position = new Vector3(at.x, topY - 0.5f, at.z);
            go.transform.localScale = new Vector3(size, 1f, size);
            made.Add(go);
            Physics.SyncTransforms();
            return go;
        }

        private static readonly Vector3 Site = new Vector3(5000f, 0f, 5000f);

        [Test]
        public void MarshGroundBelowTheArenaFloorIsTheFloor()
        {
            Slab(MarshGroundY, Site);
            float floor = MantisGround.FloorUnder(Site, null, ~0, ArenaFloor, buffer);
            Assert.AreEqual(MarshGroundY, floor, 1e-3f, "the mantis stands on the marsh ground, not 0.8 m above it");
            Assert.IsFalse(MantisGround.Grounded(0f, floor, 0.15f), "held at y 0 over that ground, it is in the air");
            Assert.IsTrue(MantisGround.Grounded(MarshGroundY, floor, 0.15f));
        }

        [Test]
        public void WithNothingUnderItTheFallbackFloorCounts()
        {
            float floor = MantisGround.FloorUnder(Site + Vector3.up * 3f, null, ~0, ArenaFloor, buffer);
            Assert.AreEqual(ArenaFloor, floor, 1e-5f, "the Arena's clearing has no ground collider");
        }

        [Test]
        public void TheMantisOwnCollidersAreNeverTheFloor()
        {
            Slab(MarshGroundY, Site);
            var mantis = new GameObject("TestMantis");
            made.Add(mantis);
            mantis.transform.position = Site;
            var leg = GameObject.CreatePrimitive(PrimitiveType.Cube);
            made.Add(leg);
            leg.transform.SetParent(mantis.transform, false);
            leg.transform.localPosition = new Vector3(0f, -0.3f, 0f);
            leg.transform.localScale = new Vector3(0.4f, 0.2f, 0.4f);
            Physics.SyncTransforms();
            Assert.AreEqual(MarshGroundY, MantisGround.FloorUnder(Site, mantis.transform, ~0, ArenaFloor, buffer), 1e-3f);
        }

        [Test]
        public void ALogUnderTheFeetIsTheFloorNotTheGroundBeneathIt()
        {
            Slab(MarshGroundY, Site);
            Slab(-0.2f, Site, 1f);
            Assert.AreEqual(-0.2f, MantisGround.FloorUnder(Site, null, ~0, ArenaFloor, buffer), 1e-3f);
        }

        // The shipped capsule: 1.3 m long, 0.25 m thick, its middle 0.05 m behind the feet.
        private static readonly MantisFootprint Footprint = new MantisFootprint(0.25f, 0.25f, 0.35f, -0.45f);

        // A wide slab whose top passes through Site, rising toward +z.
        private void Ramp(float degrees)
        {
            GameObject ramp = Slab(0f, Site);
            ramp.transform.rotation = Quaternion.Euler(-degrees, 0f, 0f);
            ramp.transform.position = Site - ramp.transform.up * 0.5f;
            Physics.SyncTransforms();
        }

        private float Rest(Vector3 feet, float yaw) => MantisGround.RestHeight(feet, yaw, Footprint,
            MantisGround.FloorUnder(feet, null, ~0, -50f, buffer), null, ~0, buffer);

        private static bool BodyTouches(float feetY, float yaw)
        {
            Vector3 middle = new Vector3(Site.x, feetY + Footprint.AxisHeight, Site.z);
            Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            return Physics.CheckCapsule(middle + forward * Footprint.Front, middle + forward * Footprint.Back, Footprint.Radius);
        }

        [Test]
        public void ABodyRestingOnASlopeIsGroundedWhicheverWayItFaces(
            [Values(20f, 30f)] float degrees, [Values(0f, 180f, 90f)] float yaw)
        {
            Ramp(degrees);
            float tan = Mathf.Tan(degrees * Mathf.Deg2Rad);
            float lean = yaw == 0f ? 0.35f * tan : yaw == 180f ? 0.45f * tan : 0f;
            float expected = lean + 0.25f * (1f / Mathf.Cos(degrees * Mathf.Deg2Rad) - 1f);

            // Where the physics holds the body, found by the body itself rather than the rule.
            Assert.IsFalse(BodyTouches(expected + 0.01f, yaw));
            Assert.IsTrue(BodyTouches(expected - 0.01f, yaw));

            Vector3 feet = Site + Vector3.up * expected;
            float rest = Rest(feet, yaw);
            Assert.AreEqual(expected, rest, 5e-3f);
            Assert.IsTrue(MantisGround.Grounded(feet.y, rest, 0.15f));
            Assert.IsFalse(MantisGround.Grounded(feet.y + 0.3f, Rest(feet + Vector3.up * 0.3f, yaw), 0.15f), "Lifted off it, it falls.");
        }

        [Test]
        public void ABodyPastALedgeFallsButOneStillHeldByItsEndDoesNot()
        {
            Slab(-3f, Site);
            Slab(0f, Site, 2f);
            Vector3 past = Site + Vector3.forward * 1.5f;
            Assert.IsFalse(MantisGround.Grounded(past.y, Rest(past, 0f), 0.15f), "Nothing under any of it but the ground 3 m down.");

            Vector3 held = Site + Vector3.forward * 1.3f;
            Assert.AreEqual(0f, Rest(held, 0f), 1e-3f);
            Assert.IsTrue(MantisGround.Grounded(held.y, Rest(held, 0f), 0.15f), "Its back end still lies on the ledge.");
        }

        [Test]
        public void ABodyLyingAcrossSomethingThinBehindItsFeetRestsOnIt()
        {
            Slab(-3f, Site);
            Slab(0f, Site + Vector3.back * 0.225f, 0.2f);
            Assert.AreEqual(-3f, MantisGround.FloorUnder(Site, null, ~0, ArenaFloor, buffer), 1e-3f, "The feet miss it.");
            Assert.AreEqual(0f, Rest(Site, 0f), 1e-3f);
            Assert.IsTrue(MantisGround.Grounded(0f, Rest(Site, 0f), 0.15f));
        }

        // Regression: a small log was taken for a flat slope, so its rest height came out too high and the mantis stood
        // about 0.1 m above the log.
        [Test]
        public void ABodyWithAnEndOnASmallLogRestsWhereItTouchesTheLog()
        {
            const float logRadius = 0.175f;
            Slab(-0.12f, Site);
            var log = new GameObject("TestLog");
            made.Add(log);
            log.transform.SetPositionAndRotation(Site + Vector3.forward * (Footprint.Front + 0.15f), Quaternion.Euler(0f, 0f, 90f));
            var capsule = log.AddComponent<CapsuleCollider>();
            capsule.radius = logRadius;
            capsule.height = 3f;
            Physics.SyncTransforms();

            float rest = Rest(Site + Vector3.up * 0.2f, 0f);
            Assert.IsFalse(BodyTouches(rest + 0.01f, 0f));
            Assert.IsTrue(BodyTouches(rest - 0.01f, 0f), "At its rest height the body is on the log, not above it.");
        }

        [Test]
        public void TheFootprintComesFromTheCapsule()
        {
            var go = new GameObject("TestMantis");
            made.Add(go);
            var capsule = go.AddComponent<CapsuleCollider>();
            capsule.direction = 2;
            capsule.radius = 0.25f;
            capsule.height = 1.3f;
            capsule.center = new Vector3(0f, 0.25f, -0.05f);
            MantisFootprint footprint = MantisFootprint.Of(capsule);
            Assert.AreEqual(Footprint.Front, footprint.Front, 1e-5f);
            Assert.AreEqual(Footprint.Back, footprint.Back, 1e-5f);
            Assert.AreEqual(0f, footprint.Clearance(1f), 1e-5f, "On the flat the feet are on the ground.");
        }

        [Test]
        public void ASlightSinkStillFindsTheGround()
        {
            Slab(MarshGroundY, Site);
            Vector3 sunk = new Vector3(Site.x, MarshGroundY - 0.1f, Site.z);
            Assert.AreEqual(MarshGroundY, MantisGround.FloorUnder(sunk, null, ~0, ArenaFloor, buffer), 1e-3f);
        }
    }
}
