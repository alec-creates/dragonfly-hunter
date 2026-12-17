using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Style B's nymph pond in mesh form, in the pond's local space (floor at y 0): a dark, faceted, gently lumpy floor,
    /// scattered stones, lily pads overhead seen from below with their stems, and the spots where light comes down.
    /// Looks only (the pond keeps its own flat floor collider). Seeded, so it repeats exactly.
    /// </summary>
    public static class UnderwaterMeshes
    {
        /// <summary>The floor never rises or sinks more than this, so nothing that walks on the flat collider floats or sinks visibly.</summary>
        public const float FloorBump = 0.12f;

        /// <summary>A faceted floor <paramref name="halfSize"/> metres each way from the centre, in cells of <paramref name="cell"/> metres.</summary>
        public static Mesh Floor(float halfSize, float cell, int seed)
        {
            cell = Mathf.Max(0.25f, cell);
            int n = Mathf.Max(1, Mathf.CeilToInt(halfSize * 2f / cell));
            var vertices = new List<Vector3>((n + 1) * (n + 1));
            for (int z = 0; z <= n; z++)
            for (int x = 0; x <= n; x++)
            {
                float jx = (LowPolyMesh.Hash(seed, x * 7919 + z, 1) - 0.5f) * cell * 0.45f;
                float jz = (LowPolyMesh.Hash(seed, x * 7919 + z, 2) - 0.5f) * cell * 0.45f;
                bool edge = x == 0 || z == 0 || x == n || z == n;
                float y = (LowPolyMesh.Hash(seed, x * 7919 + z, 3) - 0.5f) * 2f * FloorBump;
                vertices.Add(new Vector3(-halfSize + x * cell + (edge ? 0f : jx), y, -halfSize + z * cell + (edge ? 0f : jz)));
            }
            var triangles = new List<int>(n * n * 6);
            for (int z = 0; z < n; z++)
            for (int x = 0; x < n; x++)
            {
                int a = z * (n + 1) + x, b = a + 1, c = a + n + 1, d = c + 1;
                // Alternate the diagonal so the facets do not line up in stripes.
                if (((x + z) & 1) == 0) { Tri(triangles, a, c, b); Tri(triangles, b, c, d); }
                else { Tri(triangles, a, c, d); Tri(triangles, a, d, b); }
            }
            return Finish("UnderwaterFloor", vertices, triangles, 0.22f, seed);
        }

        /// <summary>
        /// <paramref name="count"/> faceted stones half sunk in the floor within <paramref name="halfSize"/>, sized
        /// <paramref name="minSize"/> to <paramref name="maxSize"/>, none inside a <paramref name="keepClear"/> circle
        /// (each one's x and z the centre, y the radius).
        /// </summary>
        public static Mesh Stones(float halfSize, int count, float minSize, float maxSize, IReadOnlyList<Vector3> keepClear, int seed)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            for (int i = 0, tries = 0; i < count && tries < count * 8; tries++)
            {
                var p = new Vector3((LowPolyMesh.Hash(seed, tries, 11) * 2f - 1f) * halfSize, 0f, (LowPolyMesh.Hash(seed, tries, 12) * 2f - 1f) * halfSize);
                if (Blocked(p, keepClear)) continue;
                float size = Mathf.Lerp(minSize, maxSize, LowPolyMesh.Hash(seed, tries, 13));
                AddStone(vertices, triangles, p, size, LowPolyMesh.Hash(seed, tries, 14) * 360f, seed + tries);
                i++;
            }
            return Finish("UnderwaterStones", vertices, triangles, 0.1f, seed);
        }

        /// <summary>
        /// Lily pads on a surface <paramref name="surface"/> metres up, seen from below (both faces drawn), and their thin
        /// stems down to the floor; <paramref name="stems"/> picks which. Pads land in the same spots for both calls.
        /// </summary>
        public static Mesh Pads(float halfSize, float surface, int count, bool stems, int seed)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            const int segments = 9;
            for (int i = 0; i < count; i++)
            {
                var c = new Vector3((LowPolyMesh.Hash(seed, i, 21) * 2f - 1f) * halfSize, surface, (LowPolyMesh.Hash(seed, i, 22) * 2f - 1f) * halfSize);
                float r = Mathf.Lerp(0.6f, 1.4f, LowPolyMesh.Hash(seed, i, 23));
                float yaw = LowPolyMesh.Hash(seed, i, 24) * Mathf.PI * 2f;
                if (stems)
                {
                    // A thin four-sided stem leaning a little, from the floor up to the pad.
                    Vector3 foot = c + new Vector3(Mathf.Cos(yaw) * r * 0.6f, -surface, Mathf.Sin(yaw) * r * 0.6f);
                    AddStem(vertices, triangles, foot, c + Vector3.down * 0.02f, 0.03f);
                    continue;
                }
                int start = vertices.Count;
                vertices.Add(c + Vector3.down * (r * 0.04f));
                const float gap = 0.5f;
                for (int k = 0; k <= segments; k++)
                {
                    float a = yaw + gap * 0.5f + (Mathf.PI * 2f - gap) * k / segments;
                    float ridge = (k % 2 == 0 ? 0.02f : -0.01f) * r;
                    vertices.Add(c + new Vector3(Mathf.Cos(a) * r, ridge, Mathf.Sin(a) * r));
                }
                for (int k = 0; k < segments; k++)
                {
                    Tri(triangles, start, start + k + 1, start + k + 2);
                    Tri(triangles, start, start + k + 2, start + k + 1);
                }
            }
            return Finish(stems ? "UnderwaterPadStems" : "UnderwaterPads", vertices, triangles, 0.05f, seed);
        }

        /// <summary>Where light comes down through the water: <paramref name="count"/> spots in the pond, seeded.</summary>
        public static List<Vector3> ShaftFeet(float halfSize, int count, int seed)
        {
            var feet = new List<Vector3>(count);
            for (int i = 0; i < count; i++)
                feet.Add(new Vector3((LowPolyMesh.Hash(seed, i, 31) * 2f - 1f) * halfSize, 0f, (LowPolyMesh.Hash(seed, i, 32) * 2f - 1f) * halfSize));
            return feet;
        }

        private static bool Blocked(Vector3 p, IReadOnlyList<Vector3> keepClear)
        {
            if (keepClear == null) return false;
            for (int k = 0; k < keepClear.Count; k++)
            {
                Vector3 c = keepClear[k];
                float dx = p.x - c.x, dz = p.z - c.z;
                // c.y carries the radius.
                if (dx * dx + dz * dz < c.y * c.y) return true;
            }
            return false;
        }

        private static void AddStone(List<Vector3> vertices, List<int> triangles, Vector3 p, float size, float yawDegrees, int seed)
        {
            const int sides = 7;
            float r = size * 0.5f;
            Quaternion turn = Quaternion.Euler(0f, yawDegrees, 0f);
            int start = vertices.Count;
            vertices.Add(p + Vector3.up * (r * (0.5f + 0.3f * LowPolyMesh.Hash(seed, 0, 41))));
            vertices.Add(p + Vector3.down * (r * 0.3f));
            for (int k = 0; k < sides; k++)
            {
                float a = Mathf.PI * 2f * k / sides;
                float j = 0.75f + 0.5f * LowPolyMesh.Hash(seed, k + 1, 42);
                vertices.Add(p + turn * new Vector3(Mathf.Cos(a) * r * j, (LowPolyMesh.Hash(seed, k + 1, 43) - 0.3f) * r * 0.4f, Mathf.Sin(a) * r * j * 0.8f));
            }
            for (int k = 0; k < sides; k++)
            {
                int a0 = start + 2 + k, a1 = start + 2 + (k + 1) % sides;
                Tri(triangles, start, a1, a0);
                Tri(triangles, start + 1, a0, a1);
            }
        }

        private static void AddStem(List<Vector3> vertices, List<int> triangles, Vector3 foot, Vector3 top, float radius)
        {
            int start = vertices.Count;
            for (int k = 0; k < 4; k++)
            {
                float a = Mathf.PI * 0.5f * k;
                var d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * radius;
                vertices.Add(foot + d);
                vertices.Add(top + d * 0.7f);
            }
            for (int k = 0; k < 4; k++)
            {
                int a0 = start + k * 2, a1 = start + ((k + 1) % 4) * 2;
                Tri(triangles, a0, a0 + 1, a1);
                Tri(triangles, a1, a0 + 1, a1 + 1);
            }
        }

        private static void Tri(List<int> t, int a, int b, int c)
        {
            t.Add(a); t.Add(b); t.Add(c);
        }

        private static Mesh Finish(string name, List<Vector3> vertices, List<int> triangles, float tilt, int seed)
        {
            var mesh = new Mesh { name = name, indexFormat = vertices.Count > 60000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, new List<Vector2>(new Vector2[vertices.Count]));
            mesh.SetTriangles(triangles, 0);
            return LowPolyMesh.Facet(mesh, tilt, seed);
        }
    }
}
