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

        [Test]
        public void ASlightSinkStillFindsTheGround()
        {
            Slab(MarshGroundY, Site);
            Vector3 sunk = new Vector3(Site.x, MarshGroundY - 0.1f, Site.z);
            Assert.AreEqual(MarshGroundY, MantisGround.FloorUnder(sunk, null, ~0, ArenaFloor, buffer), 1e-3f);
        }
    }
}
