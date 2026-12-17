using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class LowPolyMeshTests
    {
        private static void AssertFlatShaded(Mesh mesh, bool unwelded = true)
        {
            int[] t = mesh.triangles;
            Vector3[] v = mesh.vertices;
            Vector3[] n = mesh.normals;
            if (unwelded) Assert.AreEqual(t.Length, mesh.vertexCount, "every triangle has its own corners");
            for (int i = 0; i < t.Length; i += 3)
            {
                Assert.AreEqual(n[t[i]], n[t[i + 1]]);
                Assert.AreEqual(n[t[i]], n[t[i + 2]]);
                Vector3 face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                if (face.sqrMagnitude > 1e-12f) Assert.Greater(Vector3.Dot(face, n[t[i]]), 0f, "the normal follows the winding");
            }
        }

        private static void AssertFacesOutward(Mesh mesh)
        {
            int[] t = mesh.triangles;
            Vector3[] v = mesh.vertices;
            Vector3 centre = mesh.bounds.center;
            int outward = 0;
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                if (Vector3.Dot(face, (v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f - centre) > 0f) outward++;
            }
            Assert.AreEqual(t.Length / 3, outward, "every face points out");
        }

        private static void AssertSame(Mesh a, Mesh b)
        {
            CollectionAssert.AreEqual(a.vertices, b.vertices);
            CollectionAssert.AreEqual(a.triangles, b.triangles);
        }

        [Test]
        public void FacetSplitsEveryTriangleAndKeepsTheShape()
        {
            var mesh = new Mesh();
            mesh.SetVertices(new[] { Vector3.zero, Vector3.right, Vector3.forward, new Vector3(1f, 0.5f, 1f) });
            mesh.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
            mesh.RecalculateBounds();
            Bounds before = mesh.bounds;
            try
            {
                LowPolyMesh.Facet(mesh);
                Assert.AreEqual(6, mesh.vertexCount);
                Assert.AreEqual(before, mesh.bounds);
                AssertFlatShaded(mesh);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void ATiltedFacetIsSeededAndStaysNearTheFace()
        {
            Mesh a = LowPolyMesh.Facet(LowPolyMesh.Rock(1), 0.3f, 7);
            Mesh b = LowPolyMesh.Facet(LowPolyMesh.Rock(1), 0.3f, 7);
            try
            {
                CollectionAssert.AreEqual(a.normals, b.normals);
                int[] t = a.triangles;
                Vector3[] v = a.vertices;
                Vector3[] n = a.normals;
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 face = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).normalized;
                    Assert.Greater(Vector3.Dot(face, n[t[i]]), 0.8f);
                }
            }
            finally
            {
                Object.DestroyImmediate(a);
                Object.DestroyImmediate(b);
            }
        }

        [Test]
        public void RocksAreSeededLowPolyAndSitInsideAUnitSphere()
        {
            Mesh a = LowPolyMesh.Rock(3);
            Mesh b = LowPolyMesh.Rock(3);
            Mesh c = LowPolyMesh.Rock(4);
            try
            {
                AssertSame(a, b);
                CollectionAssert.AreNotEqual(a.vertices, c.vertices);
                Assert.LessOrEqual(a.triangles.Length / 3, 80);
                foreach (Vector3 v in a.vertices) Assert.LessOrEqual(v.magnitude, 0.5f + 1e-4f);
                AssertFlatShaded(a);
                AssertFacesOutward(a);
            }
            finally
            {
                Object.DestroyImmediate(a);
                Object.DestroyImmediate(b);
                Object.DestroyImmediate(c);
            }
        }

        [Test]
        public void LogsAreSeededAndFillTheUnitCylinder()
        {
            Mesh a = LowPolyMesh.Log(9);
            Mesh b = LowPolyMesh.Log(9);
            try
            {
                AssertSame(a, b);
                Assert.Less(a.triangles.Length / 3, 120);
                Assert.AreEqual(1f, a.bounds.max.y, 0.05f);
                Assert.AreEqual(-1f, a.bounds.min.y, 0.05f);
                foreach (Vector3 v in a.vertices) Assert.LessOrEqual(new Vector2(v.x, v.z).magnitude, 0.5f + 1e-4f);
                AssertFlatShaded(a);
                AssertFacesOutward(a);
            }
            finally
            {
                Object.DestroyImmediate(a);
                Object.DestroyImmediate(b);
            }
        }

        [Test]
        public void FacetedPrimitivesKeepTheBuiltInShapesSizeAndAreShared()
        {
            foreach (PrimitiveType type in new[] { PrimitiveType.Sphere, PrimitiveType.Capsule, PrimitiveType.Cylinder, PrimitiveType.Cube })
            {
                Mesh mesh = LowPolyMesh.Primitive(type);
                Assert.AreSame(mesh, LowPolyMesh.Primitive(type));
                GameObject probe = GameObject.CreatePrimitive(type);
                try
                {
                    Bounds builtIn = probe.GetComponent<MeshFilter>().sharedMesh.bounds;
                    Assert.AreEqual(builtIn.size.y, mesh.bounds.size.y, 0.05f, type.ToString());
                    Assert.AreEqual(builtIn.size.x, mesh.bounds.size.x, 0.08f, type.ToString());
                    // The built-in cube is already flat shaded, with corners shared within each side.
                    AssertFlatShaded(mesh, type != PrimitiveType.Cube);
                    if (type != PrimitiveType.Cube) Assert.LessOrEqual(mesh.triangles.Length / 3, 120, "low poly");
                }
                finally
                {
                    Object.DestroyImmediate(probe);
                }
            }
        }

        [Test]
        public void TheHashIsStableAndInRange()
        {
            Assert.AreEqual(LowPolyMesh.Hash(5, 12, 1), LowPolyMesh.Hash(5, 12, 1));
            Assert.AreNotEqual(LowPolyMesh.Hash(5, 12, 1), LowPolyMesh.Hash(5, 12, 2));
            for (int i = 0; i < 200; i++)
            {
                float h = LowPolyMesh.Hash(i, i * 3, 0);
                Assert.GreaterOrEqual(h, 0f);
                Assert.Less(h, 1f);
            }
        }
    }
}
