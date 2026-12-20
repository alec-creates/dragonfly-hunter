using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    /// <summary>
    /// Pond water is a clipped planar grid with one normal and one tangent everywhere, so it has none of the triangle
    /// fan's centre-vertex seams (the "pizza slices"). Checks the generated meshes and the saved WaterDisc asset.
    /// </summary>
    public class WaterGridMeshTests
    {
        private const string DiscAssetPath = "Assets/Art/Meshes/Generated/WaterDisc.asset";
        // A vertex of a regular grid split into triangles one way touches at most 6 of them; a fan centre touches all.
        private const int MaxTrianglesPerVertex = 6;

        [Test]
        public void TheDiscIsAUniformPlanarGridWithNoCentreFan()
        {
            Mesh mesh = WaterGridMesh.Disc(40);
            try
            {
                AssertCleanWater(mesh, 0f);
                foreach (Vector3 v in mesh.vertices)
                    Assert.LessOrEqual(new Vector2(v.x, v.z).magnitude, 0.5f + 1e-4f, "inside the unit disc");
                Assert.Greater(Area(mesh), Mathf.PI * 0.25f * 0.97f, "covers the disc");
                foreach (Vector2 uv in mesh.uv)
                {
                    Assert.That(uv.x, Is.InRange(0f, 1f));
                    Assert.That(uv.y, Is.InRange(0f, 1f));
                }
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void GeneratedPondsFollowTheirShorelineAsTheSameCleanGrid()
        {
            foreach (int seed in new[] { 42, 1337, 2024 })
            {
                MarshLayout layout = MarshGenerator.Generate(seed, new MarshGenTuning());
                Assert.Greater(layout.Ponds.Count, 0);
                foreach (MarshPond pond in layout.Ponds)
                {
                    Mesh mesh = WaterGridMesh.Pond(pond, 0.25f);
                    try
                    {
                        AssertCleanWater(mesh, 0.25f);
                        foreach (Vector3 v in mesh.vertices)
                        {
                            Vector2 d = new Vector2(v.x, v.z) - pond.Center;
                            if (d.sqrMagnitude < 1e-6f) continue;
                            float shore = MarshLayoutQueries.ShoreDistance(pond, d.normalized);
                            Assert.LessOrEqual(d.magnitude, shore + 1e-3f, "never past the shoreline (seed " + seed + ")");
                        }
                        // The shoreline polygon's own area, to check the water fills it.
                        float outline = 0f;
                        IReadOnlyList<Vector2> o = pond.Outline;
                        for (int i = 0; i < o.Count; i++)
                        {
                            Vector2 a = o[i], b = o[(i + 1) % o.Count];
                            outline += (a.x * b.y - b.x * a.y) * 0.5f;
                        }
                        Assert.Greater(Area(mesh), Mathf.Abs(outline) * 0.95f, "fills the pond (seed " + seed + ")");
                    }
                    finally
                    {
                        Object.DestroyImmediate(mesh);
                    }
                }
            }
        }

        [Test]
        public void TheSavedWaterDiscAssetIsTheCleanGrid()
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(DiscAssetPath);
            Assert.IsNotNull(mesh, DiscAssetPath + " exists (Dragonfly Hunter > Rebuild Water Assets)");
            AssertCleanWater(mesh, 0f);
        }

        private static void AssertCleanWater(Mesh mesh, float height)
        {
            Vector3[] p = mesh.vertices;
            Vector3[] normals = mesh.normals;
            Vector4[] tangents = mesh.tangents;
            Color[] colors = mesh.colors;
            int[] t = mesh.triangles;
            Assert.Greater(t.Length, 0);
            Assert.AreEqual(p.Length, normals.Length);
            Assert.AreEqual(p.Length, tangents.Length, "every vertex has a tangent");
            Assert.AreEqual(p.Length, colors.Length, "every vertex carries its shore distance");

            for (int i = 0; i < p.Length; i++)
            {
                Assert.AreEqual(height, p[i].y, 1e-5f, "flat");
                Assert.AreEqual(Vector3.up, normals[i], "uniform upward normal");
                Assert.AreEqual(WaterGridMesh.Tangent, tangents[i], "uniform tangent");
                Assert.That(colors[i].a, Is.InRange(0f, 1f));
            }
            Vector3 tangent = WaterGridMesh.Tangent;
            Assert.AreEqual(1f, tangent.magnitude, 1e-5f, "non-degenerate tangent");
            Assert.AreEqual(0f, Vector3.Dot(tangent, Vector3.up), 1e-5f, "tangent lies in the surface");

            var uses = new int[p.Length];
            for (int i = 0; i < t.Length; i += 3)
            {
                Vector3 face = Vector3.Cross(p[t[i + 1]] - p[t[i]], p[t[i + 2]] - p[t[i]]);
                Assert.Greater(face.y, 1e-6f, "triangle " + i / 3 + " faces up and is not a sliver");
                uses[t[i]]++; uses[t[i + 1]]++; uses[t[i + 2]]++;
            }
            for (int i = 0; i < uses.Length; i++)
            {
                Assert.Greater(uses[i], 0, "no unused vertices");
                Assert.LessOrEqual(uses[i], MaxTrianglesPerVertex, "vertex " + i + " is not a fan centre");
            }

            float minShore = 1f, maxShore = 0f;
            foreach (Color c in colors)
            {
                minShore = Mathf.Min(minShore, c.a);
                maxShore = Mathf.Max(maxShore, c.a);
            }
            Assert.AreEqual(0f, minShore, 1e-4f, "the rim reaches the shoreline, where the water fades out");
            Assert.Greater(maxShore, 0.85f, "the middle is deep water");
        }

        private static float Area(Mesh mesh)
        {
            Vector3[] p = mesh.vertices;
            int[] t = mesh.triangles;
            float area = 0f;
            for (int i = 0; i < t.Length; i += 3)
                area += Vector3.Cross(p[t[i + 1]] - p[t[i]], p[t[i + 2]] - p[t[i]]).magnitude * 0.5f;
            return area;
        }
    }
}
