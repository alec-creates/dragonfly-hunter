using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class MarshMeshesTests
    {
        private static MarshLayout Generate(int seed) => MarshGenerator.Generate(seed, new MarshGenTuning());

        [Test]
        public void TheGroundFollowsTheHeightFieldAndHangsASkirtDownToTheBottom()
        {
            MarshLayout layout = Generate(42);
            MarshHeightField field = layout.Terrain;
            Mesh mesh = MarshMeshes.Terrain(field, -3f);
            try
            {
                int grid = field.CountX * field.CountZ;
                Assert.AreEqual(grid + (field.CountX + field.CountZ) * 4, mesh.vertexCount);
                Vector3[] vertices = mesh.vertices;
                Vector3[] normals = mesh.normals;
                for (int z = 0; z < field.CountZ; z += 7)
                {
                    for (int x = 0; x < field.CountX; x += 5)
                    {
                        Vector3 v = vertices[z * field.CountX + x];
                        Assert.AreEqual(field[x, z], v.y, 1e-4f);
                        Assert.Greater(normals[z * field.CountX + x].y, 0.5f, "the ground faces up");
                    }
                }
                Assert.AreEqual(-3f, mesh.bounds.min.y, 1e-3f);
                Assert.AreEqual(layout.Bounds.xMin, mesh.bounds.min.x, 1e-3f);
                Assert.GreaterOrEqual(mesh.bounds.max.z, layout.Bounds.yMax - 1e-3f);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void TheSkirtFacesOutOfTheMarsh()
        {
            MarshLayout layout = Generate(7);
            Mesh mesh = MarshMeshes.Terrain(layout.Terrain, -3f);
            try
            {
                Vector3[] vertices = mesh.vertices;
                Vector3[] normals = mesh.normals;
                int skirtStart = layout.Terrain.CountX * layout.Terrain.CountZ;
                for (int i = skirtStart; i < vertices.Length; i += 3)
                {
                    var outward = new Vector2(vertices[i].x, vertices[i].z);
                    var normal = new Vector2(normals[i].x, normals[i].z);
                    Assert.Greater(Vector2.Dot(outward, normal), 0f, "skirt vertex " + i);
                }
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void PondWaterIsAFlatFanOverTheShorelineFacingUp()
        {
            MarshLayout layout = Generate(1337);
            MarshPond pond = layout.Ponds[0];
            Mesh mesh = MarshMeshes.Pond(pond, 0.25f);
            try
            {
                Assert.AreEqual(pond.Outline.Count + 1, mesh.vertexCount);
                Assert.AreEqual(pond.Outline.Count * 3, mesh.triangles.Length);
                foreach (Vector3 v in mesh.vertices) Assert.AreEqual(0.25f, v.y, 1e-5f);
                int[] t = mesh.triangles;
                Vector3[] p = mesh.vertices;
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 n = Vector3.Cross(p[t[i + 1]] - p[t[i]], p[t[i + 2]] - p[t[i]]);
                    Assert.Greater(n.y, 0f, "triangle " + i / 3 + " faces up");
                }
                foreach (Vector2 uv in mesh.uv) Assert.LessOrEqual((uv - new Vector2(0.5f, 0.5f)).magnitude, 0.5f + 1e-4f);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void ReedBladesFollowTheWindFoliageContract()
        {
            var batch = new MarshMeshes.ReedBatch();
            batch.AddBlade(new Vector3(1f, 0.2f, 2f), 2f, 0.1f, 30f, 0.2f, 0.4f);
            batch.AddBlade(new Vector3(-3f, 0f, 5f), 1.5f, 0.08f, 200f, 0.1f, 0.9f);
            Mesh mesh = batch.ToMesh("Reeds");
            try
            {
                Assert.AreEqual(2, batch.BladeCount);
                Vector3[] vertices = mesh.vertices;
                Vector2[] uv = mesh.uv;
                for (int i = 0; i < vertices.Length; i++)
                {
                    bool atTip = uv[i].y > 0.5f;
                    float baseY = i < 8 ? 0.2f : 0f;
                    if (!atTip) Assert.AreEqual(baseY, vertices[i].y, 1e-4f, "uv.y is 0 at the base");
                    else Assert.Greater(vertices[i].y, baseY + 1f, "uv.y is 1 at the tip");
                }
                Assert.AreEqual(0.4f, uv[0].x, 1e-5f, "uv.x is the blade's phase");
                Assert.AreEqual(0.9f, uv[8].x, 1e-5f);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void TheGlassStandsOnTheBoundsAndFacesIn()
        {
            var bounds = new Rect(-40f, -110f, 80f, 220f);
            Mesh mesh = MarshMeshes.GlassWalls(bounds, -3f, 40f);
            try
            {
                Assert.AreEqual(-40f, mesh.bounds.min.x, 1e-4f);
                Assert.AreEqual(110f, mesh.bounds.max.z, 1e-4f);
                Assert.AreEqual(40f, mesh.bounds.max.y, 1e-4f);
                Vector3[] vertices = mesh.vertices;
                Vector3[] normals = mesh.normals;
                for (int i = 0; i < vertices.Length; i++)
                {
                    var outward = new Vector2(vertices[i].x, vertices[i].z);
                    var normal = new Vector2(normals[i].x, normals[i].z);
                    Assert.Less(Vector2.Dot(outward, normal), 0f, "glass vertex " + i);
                }
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

        [Test]
        public void TheGroundPaintCoversTheBoundsAndRepeatsForTheSameSeed()
        {
            MarshLayout layout = Generate(42);
            Texture2D a = MarshMeshes.PaintGround(layout, 1f);
            Texture2D b = MarshMeshes.PaintGround(Generate(42), 1f);
            try
            {
                Assert.AreEqual(Mathf.RoundToInt(layout.Bounds.width), a.width);
                Assert.AreEqual(Mathf.RoundToInt(layout.Bounds.height), a.height);
                CollectionAssert.AreEqual(a.GetPixels32(), b.GetPixels32());
            }
            finally
            {
                Object.DestroyImmediate(a);
                Object.DestroyImmediate(b);
            }
        }

        [Test]
        public void FacetedPondWaterIsSeededFlatShadedAndFacesUp()
        {
            MarshLayout layout = Generate(1337);
            MarshPond pond = layout.Ponds[0];
            Mesh a = MarshMeshes.FacetedPond(pond, 0.25f, 4, 0.2f, 11);
            Mesh b = MarshMeshes.FacetedPond(pond, 0.25f, 4, 0.2f, 11);
            try
            {
                CollectionAssert.AreEqual(a.vertices, b.vertices);
                CollectionAssert.AreEqual(a.normals, b.normals);
                int n = pond.Outline.Count;
                Assert.AreEqual(n * (2 * 4 - 1) * 3, a.triangles.Length);
                Assert.AreEqual(a.triangles.Length, a.vertexCount, "flat shaded");
                int[] t = a.triangles;
                Vector3[] p = a.vertices;
                for (int i = 0; i < t.Length; i += 3)
                {
                    Assert.AreEqual(0.25f, p[t[i]].y, 1e-5f);
                    Vector3 face = Vector3.Cross(p[t[i + 1]] - p[t[i]], p[t[i + 2]] - p[t[i]]);
                    Assert.Greater(face.y, 0f, "triangle " + i / 3 + " faces up");
                    Assert.Greater(a.normals[t[i]].y, 0.9f, "the tilt only glints");
                }
                foreach (Vector2 uv in a.uv) Assert.LessOrEqual((uv - new Vector2(0.5f, 0.5f)).magnitude, 0.5f + 1e-4f);
            }
            finally
            {
                Object.DestroyImmediate(a);
                Object.DestroyImmediate(b);
            }
        }

        [Test]
        public void FoldedReedBladesFollowTheWindFoliageContract()
        {
            var batch = new MarshMeshes.ReedBatch();
            batch.AddFoldedBlade(new Vector3(1f, 0.2f, 2f), 2f, 0.12f, 30f, 0.3f, 0.4f);
            Mesh mesh = batch.ToMesh("Reeds");
            try
            {
                Assert.AreEqual(1, batch.BladeCount);
                Assert.AreEqual(10, mesh.triangles.Length / 3);
                Vector3[] v = mesh.vertices;
                Vector2[] uv = mesh.uv;
                for (int i = 0; i < v.Length; i++)
                {
                    Assert.AreEqual(0.4f, uv[i].x, 1e-5f, "the sway phase rides in uv.x");
                    Assert.AreEqual((v[i].y - 0.2f) / 2f, uv[i].y, 1e-4f, "uv.y is the height up the blade");
                }
                Assert.AreEqual(2.2f, mesh.bounds.max.y, 1e-4f);
            }
            finally
            {
                Object.DestroyImmediate(mesh);
            }
        }

    }
}
