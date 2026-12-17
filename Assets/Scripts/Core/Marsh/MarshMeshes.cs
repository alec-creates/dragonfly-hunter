using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Meshes for a generated marsh, built at runtime from its <see cref="MarshLayout"/>: the ground with a soil skirt
    /// down the glass, flat pond water from each shoreline, swaying reed blades (the WindFoliage contract: uv.y 0 at the
    /// base to 1 at the tip, uv.x a per-blade phase), and the four glass walls. Also paints the ground's colour map.
    /// </summary>
    public static class MarshMeshes
    {
        /// <summary>Metres of ground per tile of the ground material's detail grain.</summary>
        public const float GrainTile = 2f;

        /// <summary>The ground grid plus an outward-facing skirt from its edge down to <paramref name="skirtBottom"/>.</summary>
        public static Mesh Terrain(MarshHeightField field, float skirtBottom)
        {
            int nx = field.CountX;
            int nz = field.CountZ;
            var vertices = new List<Vector3>(nx * nz + (nx + nz) * 4);
            var uv = new List<Vector2>(vertices.Capacity);
            var triangles = new List<int>((nx - 1) * (nz - 1) * 6 + (nx + nz) * 12);

            for (int z = 0; z < nz; z++)
            {
                for (int x = 0; x < nx; x++)
                {
                    vertices.Add(new Vector3(field.Origin.x + x * field.Spacing, field[x, z], field.Origin.y + z * field.Spacing));
                    uv.Add(new Vector2(x / (float)(nx - 1), z / (float)(nz - 1)));
                }
            }
            for (int z = 0; z < nz - 1; z++)
            {
                for (int x = 0; x < nx - 1; x++)
                {
                    int i = z * nx + x;
                    // Clockwise seen from above, so the face points up.
                    triangles.Add(i); triangles.Add(i + nx); triangles.Add(i + 1);
                    triangles.Add(i + 1); triangles.Add(i + nx); triangles.Add(i + nx + 1);
                }
            }

            // Skirt: one strip per side, its own vertices so the edge stays sharp.
            AddSkirt(field, vertices, uv, triangles, skirtBottom, nx, 1, 0, 0, true);              // south (z = 0), faces -Z
            AddSkirt(field, vertices, uv, triangles, skirtBottom, nx, 1, 0, nz - 1, false);        // north, faces +Z
            AddSkirt(field, vertices, uv, triangles, skirtBottom, nz, 0, 1, 0, false);             // west (x = 0), faces -X
            AddSkirt(field, vertices, uv, triangles, skirtBottom, nz, 0, 1, nx - 1, true);         // east, faces +X

            var mesh = new Mesh { name = "GeneratedMarshGround", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        // Walks one edge of the grid (dx/dz step per sample, fixed = the other index) and hangs a wall below it.
        private static void AddSkirt(MarshHeightField field, List<Vector3> vertices, List<Vector2> uv, List<int> triangles,
                                     float bottom, int count, int dx, int dz, int fixedIndex, bool flip)
        {
            int start = vertices.Count;
            for (int k = 0; k < count; k++)
            {
                int x = dx == 1 ? k : fixedIndex;
                int z = dz == 1 ? k : fixedIndex;
                var top = new Vector3(field.Origin.x + x * field.Spacing, field[x, z], field.Origin.y + z * field.Spacing);
                vertices.Add(top);
                vertices.Add(new Vector3(top.x, Mathf.Min(bottom, top.y - 0.1f), top.z));
                float u = k / (float)(count - 1);
                uv.Add(new Vector2(u, 0.02f));
                uv.Add(new Vector2(u, 0f));
            }
            for (int k = 0; k < count - 1; k++)
            {
                int a = start + k * 2;
                int b = a + 2;
                if (flip)
                {
                    triangles.Add(a); triangles.Add(b); triangles.Add(a + 1);
                    triangles.Add(b); triangles.Add(b + 1); triangles.Add(a + 1);
                }
                else
                {
                    triangles.Add(a); triangles.Add(a + 1); triangles.Add(b);
                    triangles.Add(b); triangles.Add(a + 1); triangles.Add(b + 1);
                }
            }
        }

        /// <summary>
        /// A pond's flat water at height <paramref name="y"/>: a fan from the centre to every shoreline point. UVs put the
        /// shoreline on the unit circle, so a round rim mask fades the edge like the hand-made ponds.
        /// </summary>
        public static Mesh Pond(MarshPond pond, float y)
        {
            IReadOnlyList<Vector2> outline = pond.Outline;
            int n = outline.Count;
            var vertices = new Vector3[n + 1];
            var uv = new Vector2[n + 1];
            var normals = new Vector3[n + 1];
            var triangles = new int[n * 3];
            vertices[0] = new Vector3(pond.Center.x, y, pond.Center.y);
            uv[0] = new Vector2(0.5f, 0.5f);
            for (int i = 0; i < n; i++)
            {
                Vector2 p = outline[i];
                vertices[i + 1] = new Vector3(p.x, y, p.y);
                Vector2 d = p - pond.Center;
                Vector2 dir = d.sqrMagnitude > 1e-6f ? d.normalized : Vector2.right;
                uv[i + 1] = new Vector2(0.5f + dir.x * 0.5f, 0.5f + dir.y * 0.5f);
                // The outline runs counter-clockwise seen from above; this winding faces up.
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = 1 + (i + 1) % n;
                triangles[i * 3 + 2] = 1 + i;
            }
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            var mesh = new Mesh { name = "GeneratedPond", vertices = vertices, uv = uv, normals = normals, triangles = triangles };
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        // A folded blade's rows: height fraction and width fraction at each.
        private static readonly float[] FoldRows = { 0f, 0.45f, 0.8f };
        private static readonly float[] FoldWidths = { 1f, 0.85f, 0.5f };

        /// <summary>
        /// Style B pond water: the shoreline fan split into <paramref name="rings"/> rings, the inner corners nudged along their spokes by a
        /// seeded jitter and every face flat shaded with its normal tilted by <paramref name="tilt"/>, so the still,
        /// flat surface glints facet by facet. UVs keep the round rim mask of <see cref="Pond"/>.
        /// </summary>
        public static Mesh FacetedPond(MarshPond pond, float y, int rings, float tilt, int seed)
        {
            IReadOnlyList<Vector2> outline = pond.Outline;
            int n = outline.Count;
            rings = Mathf.Max(1, rings);
            var vertices = new List<Vector3>(n * rings + 1);
            var uv = new List<Vector2>(vertices.Capacity);
            var triangles = new List<int>(n * 3 * (2 * rings - 1));
            vertices.Add(new Vector3(pond.Center.x, y, pond.Center.y));
            uv.Add(new Vector2(0.5f, 0.5f));
            for (int r = 1; r <= rings; r++)
            {
                float f = r / (float)rings;
                for (int i = 0; i < n; i++)
                {
                    Vector2 d = outline[i] - pond.Center;
                    // Inner rings wobble in and out along their spoke only, never past half a ring, so no face folds over.
                    float along = r < rings ? f + (LowPolyMesh.Hash(seed, r * n + i, 1) - 0.5f) * (0.5f / rings) : f;
                    Vector2 p = pond.Center + d * along;
                    vertices.Add(new Vector3(p.x, y, p.y));
                    Vector2 dir = d.sqrMagnitude > 1e-6f ? d.normalized : Vector2.right;
                    uv.Add(new Vector2(0.5f + dir.x * 0.5f * f, 0.5f + dir.y * 0.5f * f));
                }
            }
            for (int i = 0; i < n; i++)
            {
                triangles.Add(0); triangles.Add(1 + (i + 1) % n); triangles.Add(1 + i);
            }
            for (int r = 1; r < rings; r++)
            {
                int inner = 1 + (r - 1) * n;
                int outer = 1 + r * n;
                for (int i = 0; i < n; i++)
                {
                    int i1 = (i + 1) % n;
                    triangles.Add(inner + i); triangles.Add(inner + i1); triangles.Add(outer + i);
                    triangles.Add(inner + i1); triangles.Add(outer + i1); triangles.Add(outer + i);
                }
            }
            var mesh = new Mesh { name = "GeneratedPond" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(triangles, 0);
            return LowPolyMesh.Facet(mesh, tilt, seed);
        }

        /// <summary>Collects reed blades and turns them into one mesh.</summary>
        public sealed class ReedBatch
        {
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Vector2> uv = new List<Vector2>();
            private readonly List<Vector3> normals = new List<Vector3>();
            private readonly List<int> triangles = new List<int>();

            public int BladeCount { get; private set; }

            /// <summary>
            /// One blade: two crossed, two-sided tapering cards standing on <paramref name="root"/>. Both sides share the
            /// card's vertices, so the normal is set across the card (WindFoliage lights either side the same).
            /// </summary>
            public void AddBlade(Vector3 root, float height, float width, float yawDegrees, float lean, float phase)
            {
                float yaw = yawDegrees * Mathf.Deg2Rad;
                var tip = new Vector3(root.x + Mathf.Cos(yaw) * lean, root.y + height, root.z + Mathf.Sin(yaw) * lean);
                for (int card = 0; card < 2; card++)
                {
                    float a = yaw + card * Mathf.PI * 0.5f;
                    var side = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * (width * 0.5f);
                    var across = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a));
                    int s = vertices.Count;
                    for (int k = 0; k < 4; k++) normals.Add(across);
                    vertices.Add(root - side);
                    vertices.Add(root + side);
                    vertices.Add(tip + side * 0.15f);
                    vertices.Add(tip - side * 0.15f);
                    uv.Add(new Vector2(phase, 0f));
                    uv.Add(new Vector2(phase, 0f));
                    uv.Add(new Vector2(phase, 1f));
                    uv.Add(new Vector2(phase, 1f));
                    // Front and back.
                    triangles.Add(s); triangles.Add(s + 2); triangles.Add(s + 1);
                    triangles.Add(s); triangles.Add(s + 3); triangles.Add(s + 2);
                    triangles.Add(s); triangles.Add(s + 1); triangles.Add(s + 2);
                    triangles.Add(s); triangles.Add(s + 2); triangles.Add(s + 3);
                }
                BladeCount++;
            }

            /// <summary>
            /// One style B blade: a single folded strip (a V crease down its middle, so its two halves catch the light
            /// differently) tapering to a point, curving over by <paramref name="lean"/>. Drawn from both sides by the
            /// material (WindFoliage with Cull Off), so it costs 10 triangles where the crossed cards cost 8.
            /// </summary>
            public void AddFoldedBlade(Vector3 root, float height, float width, float yawDegrees, float lean, float phase, float fold = 0.35f)
            {
                float yaw = yawDegrees * Mathf.Deg2Rad;
                var side = new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw));
                var across = new Vector3(-Mathf.Sin(yaw), 0f, Mathf.Cos(yaw));
                int s = vertices.Count;
                // Rows up the blade: how far up, and how wide there.
                for (int row = 0; row < FoldRows.Length; row++)
                {
                    float t = FoldRows[row];
                    float half = width * 0.5f * FoldWidths[row];
                    Vector3 spine = root + Vector3.up * (height * t) + across * (lean * t * t);
                    // The crease sits back from the edges, which makes the V.
                    Vector3 crease = across * (-fold * half);
                    vertices.Add(spine - side * half);
                    vertices.Add(spine + crease);
                    vertices.Add(spine + side * half);
                    for (int k = 0; k < 3; k++)
                    {
                        uv.Add(new Vector2(phase, t));
                        normals.Add(across);
                    }
                }
                int tip = vertices.Count;
                vertices.Add(root + Vector3.up * height + across * lean);
                uv.Add(new Vector2(phase, 1f));
                normals.Add(across);

                for (int row = 0; row < FoldRows.Length - 1; row++)
                {
                    int a = s + row * 3;
                    int b = a + 3;
                    for (int k = 0; k < 2; k++)
                    {
                        triangles.Add(a + k); triangles.Add(b + k); triangles.Add(a + k + 1);
                        triangles.Add(a + k + 1); triangles.Add(b + k); triangles.Add(b + k + 1);
                    }
                }
                int last = s + (FoldRows.Length - 1) * 3;
                triangles.Add(last); triangles.Add(tip); triangles.Add(last + 1);
                triangles.Add(last + 1); triangles.Add(tip); triangles.Add(last + 2);
                BladeCount++;
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name, indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uv);
                mesh.SetNormals(normals);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }
        }

        /// <summary>The four glass walls standing on <paramref name="bounds"/>' edges, from <paramref name="bottom"/> to <paramref name="top"/>.</summary>
        public static Mesh GlassWalls(Rect bounds, float bottom, float top)
        {
            var corners = new[]
            {
                new Vector2(bounds.xMin, bounds.yMin), new Vector2(bounds.xMax, bounds.yMin),
                new Vector2(bounds.xMax, bounds.yMax), new Vector2(bounds.xMin, bounds.yMax),
            };
            var vertices = new Vector3[16];
            var uv = new Vector2[16];
            var triangles = new int[24];
            for (int w = 0; w < 4; w++)
            {
                Vector2 a = corners[w];
                Vector2 b = corners[(w + 1) % 4];
                float length = (b - a).magnitude;
                int s = w * 4;
                vertices[s] = new Vector3(a.x, bottom, a.y);
                vertices[s + 1] = new Vector3(b.x, bottom, b.y);
                vertices[s + 2] = new Vector3(b.x, top, b.y);
                vertices[s + 3] = new Vector3(a.x, top, a.y);
                // World-scale UVs so the shimmer bands keep one size on every wall.
                uv[s] = new Vector2(0f, bottom);
                uv[s + 1] = new Vector2(length, bottom);
                uv[s + 2] = new Vector2(length, top);
                uv[s + 3] = new Vector2(0f, top);
                int t = w * 6;
                // Faces into the marsh (the glass shader draws both sides anyway).
                triangles[t] = s; triangles[t + 1] = s + 1; triangles[t + 2] = s + 2;
                triangles[t + 3] = s; triangles[t + 4] = s + 2; triangles[t + 5] = s + 3;
            }
            var mesh = new Mesh { name = "TerrariumGlass", vertices = vertices, uv = uv, triangles = triangles };
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// The ground's colour map over <see cref="MarshLayout.Bounds"/>: mottled grass, dark mud and damp ground round
        /// every pond, and lighter, drier grass on the rises. <paramref name="pixelsPerMetre"/> sets the resolution.
        /// </summary>
        public static Texture2D PaintGround(MarshLayout layout, float pixelsPerMetre) =>
            PaintGround(layout, pixelsPerMetre, MarshPalette.Load());

        /// <summary>The ground's colour map in <paramref name="palette"/>'s colours.</summary>
        public static Texture2D PaintGround(MarshLayout layout, float pixelsPerMetre, MarshPalette palette)
        {
            Rect b = layout.Bounds;
            int w = Mathf.Max(8, Mathf.RoundToInt(b.width * pixelsPerMetre));
            int h = Mathf.Max(8, Mathf.RoundToInt(b.height * pixelsPerMetre));
            var pixels = new Color32[w * h];
            Color grassA = palette.grassDark;
            Color grassB = palette.grassLight;
            Color moss = palette.moss;
            Color dry = palette.dryGrass;
            Color wetMud = palette.wetMud;
            Color damp = palette.dampGround;
            int salt = layout.Seed;

            for (int y = 0; y < h; y++)
            {
                float wz = b.yMin + (y + 0.5f) / h * b.height;
                for (int x = 0; x < w; x++)
                {
                    float wx = b.xMin + (x + 0.5f) / w * b.width;
                    Color c = Color.Lerp(grassA, grassB, Noise(salt, wx * 0.08f, wz * 0.08f));
                    c = Color.Lerp(c, moss, Soft(Noise(salt + 2, wx * 0.11f, wz * 0.11f), 0.6f, 0.12f) * 0.8f);
                    float height = layout.Terrain.SampleHeight(wx, wz);
                    c = Color.Lerp(c, dry, Soft(height, 0.6f, 0.35f) * 0.55f);

                    float shore = float.MaxValue;
                    for (int p = 0; p < layout.Ponds.Count; p++)
                    {
                        MarshPond pond = layout.Ponds[p];
                        float d = (new Vector2(wx, wz) - pond.Center).magnitude - pond.Radius;
                        if (d < shore) shore = d;
                    }
                    float wobble = (Noise(salt + 9, wx * 0.5f, wz * 0.5f) - 0.5f) * 1.2f;
                    c = Color.Lerp(c, damp, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.5f, 5f, shore + wobble)));
                    c = Color.Lerp(c, wetMud, 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-1.5f, 1.8f, shore + wobble)));
                    pixels[y * w + x] = c;
                }
            }

            var texture = new Texture2D(w, h, TextureFormat.RGBA32, true) { name = "GeneratedMarshPaint", wrapMode = TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(true, false);
            return texture;
        }

        private static float Soft(float value, float threshold, float softness) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(threshold - softness, threshold + softness, value));

        // Two octaves of smoothed lattice noise in [0, 1].
        private static float Noise(int seed, float x, float z) =>
            0.65f * Value(seed, x, z) + 0.35f * Value(seed + 1, x * 2.3f + 5.1f, z * 2.3f - 3.7f);

        private static float Value(int seed, float x, float z)
        {
            int x0 = Mathf.FloorToInt(x);
            int z0 = Mathf.FloorToInt(z);
            float tx = x - x0;
            float tz = z - z0;
            tx = tx * tx * (3f - 2f * tx);
            tz = tz * tz * (3f - 2f * tz);
            float a = Mathf.Lerp(Lattice(seed, x0, z0), Lattice(seed, x0 + 1, z0), tx);
            float c = Mathf.Lerp(Lattice(seed, x0, z0 + 1), Lattice(seed, x0 + 1, z0 + 1), tx);
            return Mathf.Lerp(a, c, tz);
        }

        private static float Lattice(int seed, int x, int z)
        {
            unchecked
            {
                uint h = (uint)seed * 0x27D4EB2Du ^ (uint)x * 0x165667B1u ^ (uint)z * 0x9E3779B1u;
                h ^= h >> 15;
                h *= 0x85EBCA6Bu;
                h ^= h >> 13;
                return (h >> 8) * (1f / 16777216f);
            }
        }
    }
}
