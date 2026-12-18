using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class CreatureBodyMeshBuilderTests
    {
        private readonly List<Mesh> made = new List<Mesh>();

        [TearDown]
        public void TearDown()
        {
            foreach (Mesh mesh in made) Object.DestroyImmediate(mesh);
            made.Clear();
        }

        private Mesh Build(BodySpine spine, int rings = CreatureBodyMeshBuilder.DefaultRings, int sides = CreatureBodyMeshBuilder.DefaultSides)
        {
            Mesh mesh = CreatureBodyMeshBuilder.Build(spine, rings, sides);
            made.Add(mesh);
            return mesh;
        }

        [TestCase(SpeciesId.Dragonfly)]
        [TestCase(SpeciesId.Moth)]
        [TestCase(SpeciesId.PrayingMantis)]
        public void BodyIsAClosedOutwardFacingFacetedMesh(SpeciesId species)
        {
            const int rings = 12, sides = 8;
            Mesh mesh = Build(CreatureTemplate.SpineFor(species), rings, sides);
            Vector3[] vertices = mesh.vertices;
            Vector3[] normals = mesh.normals;
            int[] triangles = mesh.triangles;

            Assert.AreEqual(((rings - 1) * sides * 2 + sides * 2) * 3, triangles.Length);
            Assert.AreEqual(triangles.Length, vertices.Length, "faceted: every triangle has its own corners");
            Assert.AreEqual(vertices.Length, normals.Length);
            for (int i = 0; i < vertices.Length; i++)
            {
                Assert.IsFalse(float.IsNaN(vertices[i].x + vertices[i].y + vertices[i].z));
                Assert.AreEqual(1f, normals[i].magnitude, 1e-3f);
            }
            for (int i = 0; i < triangles.Length; i += 3)
            {
                Assert.AreEqual(normals[i], normals[i + 1], "one flat normal per face");
                Assert.AreEqual(normals[i], normals[i + 2]);
            }

            // Weld corners by position: every edge must be shared by exactly two faces, running opposite ways.
            var ids = new Dictionary<Vector3Int, int>();
            var welded = new int[triangles.Length];
            for (int i = 0; i < triangles.Length; i++)
            {
                Vector3 v = vertices[triangles[i]];
                var key = new Vector3Int(Mathf.RoundToInt(v.x * 1e5f), Mathf.RoundToInt(v.y * 1e5f), Mathf.RoundToInt(v.z * 1e5f));
                if (!ids.TryGetValue(key, out int id)) ids[key] = id = ids.Count;
                welded[i] = id;
            }
            Assert.AreEqual(rings * sides + 2, ids.Count, "ring corners plus two cap tips");

            var edges = new Dictionary<(int, int), int>();
            for (int i = 0; i < welded.Length; i += 3)
            {
                for (int k = 0; k < 3; k++)
                {
                    var edge = (welded[i + k], welded[i + (k + 1) % 3]);
                    Assert.AreNotEqual(edge.Item1, edge.Item2, "no degenerate faces");
                    edges.TryGetValue(edge, out int count);
                    edges[edge] = count + 1;
                }
            }
            foreach (KeyValuePair<(int, int), int> edge in edges)
            {
                Assert.AreEqual(1, edge.Value, "each directed edge once");
                Assert.IsTrue(edges.ContainsKey((edge.Key.Item2, edge.Key.Item1)), "and its twin runs the other way");
            }

            // Positive signed volume: the faces point out of the body, which Unity draws as the front.
            float volume = 0f;
            for (int i = 0; i < triangles.Length; i += 3)
                volume += Vector3.Dot(vertices[triangles[i]], Vector3.Cross(vertices[triangles[i + 1]], vertices[triangles[i + 2]])) / 6f;
            Assert.Greater(volume, 0f);
        }

        [Test]
        public void BuildIsDeterministic()
        {
            BodySpine spine = CreatureTemplate.SpineFor(SpeciesId.PrayingMantis);
            Mesh a = Build(spine);
            Mesh b = Build(spine.Clone());
            CollectionAssert.AreEqual(a.vertices, b.vertices);
            CollectionAssert.AreEqual(a.normals, b.normals);
            CollectionAssert.AreEqual(a.triangles, b.triangles);
            CollectionAssert.AreEqual(a.uv, b.uv);
        }

        [Test]
        public void SegmentCountsAreClamped()
        {
            Mesh mesh = Build(CreatureTemplate.SpineFor(SpeciesId.Moth), 1, 1000);
            int rings = CreatureBodyMeshBuilder.MinRings, sides = CreatureBodyMeshBuilder.MaxSides;
            Assert.AreEqual(((rings - 1) * sides * 2 + sides * 2) * 3, mesh.triangles.Length);
        }

        [Test]
        public void BoundsFollowResizedAndMovedPegs()
        {
            BodySpine spine = CreatureTemplate.SpineFor(SpeciesId.Dragonfly);
            Bounds before = Build(spine).bounds;

            spine.ResizePeg(4, 0.3f, 0.25f);
            Bounds fatter = Build(spine).bounds;
            Assert.Greater(fatter.size.x, before.size.x + 0.25f);
            Assert.Greater(fatter.size.y, before.size.y + 0.2f);

            BodyPeg tail = spine.GetPeg(0);
            spine.MovePeg(0, tail.Position + new Vector3(0f, 0f, -0.5f));
            Bounds longer = Build(spine).bounds;
            Assert.Greater(longer.size.z, fatter.size.z + 0.45f);
            Assert.Less(longer.min.z, fatter.min.z - 0.45f);

            spine.MovePeg(spine.PegCount - 1, spine.GetPeg(spine.PegCount - 1).Position + Vector3.up * 0.4f);
            Assert.Greater(Build(spine).bounds.max.y, longer.max.y + 0.15f, "lifting the head bends the body up");
        }

        [Test]
        public void EvaluateSurfaceSitsOnTheMorphedSurface()
        {
            const int rings = 10, sides = 8;
            BodySpine spine = CreatureTemplate.SpineFor(SpeciesId.Dragonfly);
            AssertOnMesh(spine, rings, sides);

            BodySpineSample mid = spine.Sample(0.5f);
            BodySurfacePoint top = CreatureBodyMeshBuilder.EvaluateSurface(spine, 0.5f, 0f);
            BodySurfacePoint side = CreatureBodyMeshBuilder.EvaluateSurface(spine, 0.5f, 90f);
            Assert.AreEqual(mid.RadiusY, Vector3.Distance(top.Position, mid.Center), 1e-4f);
            Assert.AreEqual(mid.RadiusX, Vector3.Distance(side.Position, mid.Center), 1e-4f);
            Assert.Greater(Vector3.Dot(top.Normal, Vector3.up), 0.99f);
            Assert.Greater(Vector3.Dot(side.Normal, Vector3.right), 0.99f);
            Assert.Less(CreatureBodyMeshBuilder.EvaluateSurface(spine, 0.5f, 270f).Normal.x, -0.99f);

            // Fatten and bend the body: the surface point moves with it and still lands on the new mesh.
            int peg = 4;
            BodySurfacePoint onThorax = CreatureBodyMeshBuilder.EvaluateSurface(spine, 0.7f, 90f);
            spine.ResizePeg(peg, 0.3f, 0.3f);
            spine.MovePeg(peg, spine.GetPeg(peg).Position + Vector3.up * 0.2f);
            BodySurfacePoint moved = CreatureBodyMeshBuilder.EvaluateSurface(spine, 0.7f, 90f);
            Assert.Greater(moved.Position.x, onThorax.Position.x + 0.05f, "a wider body pushes side parts out");
            AssertOnMesh(spine, rings, sides);
        }

        [Test]
        public void PegsStackStraightUpIntoACleanColumn()
        {
            var list = new List<BodyPeg>();
            for (int i = 0; i < 5; i++) list.Add(new BodyPeg(new Vector3(0f, 0f, i * 0.2f), 0.08f, 0.08f));
            var spine = new BodySpine(list);
            // Drag the last two pegs into a column above z = 0.6, back and forth as a player would.
            for (int pass = 0; pass < 10; pass++)
            {
                spine.MovePeg(3, new Vector3(0f, 0.2f, 0.6f));
                spine.MovePeg(4, new Vector3(0f, 0.4f, 0.6f));
            }
            Vector3 low = spine.GetPeg(3).Position, high = spine.GetPeg(4).Position;
            Assert.AreEqual(low.z, high.z, 2e-3f, "the head sits straight above the peg below it");
            Assert.AreEqual(0.2f, high.y - low.y, 2e-3f);
            CreatureBlueprintTests.AssertChainHolds(spine);

            for (int i = 0; i <= 40; i++)
            {
                BodySpineSample s = spine.Sample(i / 40f);
                Assert.AreEqual(1f, s.Tangent.magnitude, 1e-3f);
                Assert.AreEqual(0f, Vector3.Dot(s.Tangent, s.Up), 1e-3f);
                Assert.AreEqual(1f, Mathf.Abs(s.Right.x), 1e-3f, "a stacked body still mirrors across X");
            }

            Mesh mesh = Build(spine);
            foreach (Vector3 v in mesh.vertices) Assert.IsFalse(float.IsNaN(v.x + v.y + v.z), "no broken vertices");
            foreach (Vector3 n in mesh.normals) Assert.AreEqual(1f, n.magnitude, 1e-3f, "no degenerate faces");
            Assert.Greater(mesh.bounds.max.y, 0.4f, "the column stands up");
        }

        [Test]
        public void AnOldTwistedFileBuildsTheSameMeshAsAnUntwistedOne()
        {
            string Pegs(string twist) =>
                "{\"species\":0,\"spine\":{\"pegs\":[" +
                "{\"position\":{\"x\":0,\"y\":0,\"z\":0},\"radiusX\":0.12,\"radiusY\":0.06" + twist + "}," +
                "{\"position\":{\"x\":0,\"y\":0.05,\"z\":0.25},\"radiusX\":0.12,\"radiusY\":0.06" + twist + "}," +
                "{\"position\":{\"x\":0,\"y\":0.1,\"z\":0.5},\"radiusX\":0.12,\"radiusY\":0.06" + twist + "}]}}";
            BodySpine twisted = CreatureBlueprintJson.Load(Pegs(",\"twistDeg\":75")).Spine;
            BodySpine plain = CreatureBlueprintJson.Load(Pegs("")).Spine;
            Vector3[] a = Build(twisted).vertices, b = Build(plain).vertices;
            Assert.AreEqual(b.Length, a.Length);
            for (int i = 0; i < a.Length; i++) Assert.Less(Vector3.Distance(a[i], b[i]), 1e-6f);
        }

        [Test]
        public void PartPoseStandsOnTheSurfaceFacingOut()
        {
            BodySpine spine = CreatureTemplate.SpineFor(SpeciesId.Moth);
            var placement = new PartPlacement("mo_soft_eyes", 0.8f, 90f, 0.02f, Vector3.zero, 1f, false, 0);
            Pose pose = CreatureBodyMeshBuilder.PartPose(spine, placement);
            BodySurfacePoint surface = CreatureBodyMeshBuilder.EvaluateSurface(spine, 0.8f, 90f);
            Assert.That(Vector3.Distance(pose.position, surface.Position + surface.Normal * 0.02f), Is.LessThan(1e-5f));
            Assert.Greater(Vector3.Dot(pose.rotation * Vector3.up, surface.Normal), 0.999f);
            Assert.Greater((pose.rotation * Vector3.forward).z, 0.5f, "parts face toward the head");
        }

        // Every ring/side surface point is a corner of the built mesh.
        private void AssertOnMesh(BodySpine spine, int rings, int sides)
        {
            Mesh mesh = Build(spine, rings, sides);
            Vector3[] vertices = mesh.vertices;
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    Vector3 p = CreatureBodyMeshBuilder.EvaluateSurface(spine, (float)r / (rings - 1), 360f * s / sides).Position;
                    float best = float.MaxValue;
                    foreach (Vector3 v in vertices) best = Mathf.Min(best, (v - p).sqrMagnitude);
                    Assert.Less(best, 1e-10f, $"ring {r} side {s}");
                }
            }
        }
    }
}
