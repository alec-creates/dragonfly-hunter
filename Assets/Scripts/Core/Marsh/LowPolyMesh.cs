using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The style B look in mesh form: faceted, flat-shaded geometry. <see cref="Facet"/> gives every triangle its own
    /// corners and one normal, optionally tilting each face a little (so even flat ground and water catch the light
    /// face by face) and pinning each face to the colour at its centre (so a painted colour map reads as flat facets).
    /// Also the marsh's low-poly props in the unit space of Unity's primitives, so they drop onto the same transforms and
    /// colliders: a rock in the unit sphere and a log in the unit cylinder. Everything is seeded and repeats exactly.
    /// </summary>
    public static class LowPolyMesh
    {
        /// <summary>
        /// Unwelds <paramref name="mesh"/> in place so every triangle is flat shaded. <paramref name="normalTilt"/> (0 to
        /// about 0.4) leans each face's normal by a seeded amount; <paramref name="flatUv"/> moves all three corners of a
        /// face to its centre's UV. Keeps the mesh's index format wide enough for the new vertex count.
        /// </summary>
        public static Mesh Facet(Mesh mesh, float normalTilt = 0f, int seed = 0, bool flatUv = false)
        {
            Vector3[] vertices = mesh.vertices;
            Vector2[] uv = mesh.uv;
            bool hasUv = uv != null && uv.Length == vertices.Length;
            int[] triangles = mesh.triangles;
            int count = triangles.Length;
            var outVertices = new Vector3[count];
            var outNormals = new Vector3[count];
            var outUv = new Vector2[count];
            var outTriangles = new int[count];

            for (int i = 0; i < count; i += 3)
            {
                Vector3 a = vertices[triangles[i]];
                Vector3 b = vertices[triangles[i + 1]];
                Vector3 c = vertices[triangles[i + 2]];
                Vector3 n = Vector3.Cross(b - a, c - a);
                n = n.sqrMagnitude > 1e-12f ? n.normalized : Vector3.up;
                if (normalTilt > 0f)
                {
                    int face = i / 3;
                    var lean = new Vector3(Hash(seed, face, 1) - 0.5f, Hash(seed, face, 2) - 0.5f, Hash(seed, face, 3) - 0.5f);
                    n = (n + Vector3.ProjectOnPlane(lean, n) * (normalTilt * 2f)).normalized;
                }
                outVertices[i] = a;
                outVertices[i + 1] = b;
                outVertices[i + 2] = c;
                outNormals[i] = outNormals[i + 1] = outNormals[i + 2] = n;
                if (hasUv)
                {
                    Vector2 ua = uv[triangles[i]], ub = uv[triangles[i + 1]], uc = uv[triangles[i + 2]];
                    if (flatUv)
                    {
                        Vector2 centre = (ua + ub + uc) / 3f;
                        outUv[i] = outUv[i + 1] = outUv[i + 2] = centre;
                    }
                    else
                    {
                        outUv[i] = ua;
                        outUv[i + 1] = ub;
                        outUv[i + 2] = uc;
                    }
                }
                outTriangles[i] = i;
                outTriangles[i + 1] = i + 1;
                outTriangles[i + 2] = i + 2;
            }

            mesh.Clear();
            mesh.indexFormat = count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16;
            mesh.vertices = outVertices;
            mesh.normals = outNormals;
            mesh.uv = outUv;
            mesh.triangles = outTriangles;
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// A lumpy boulder that fits Unity's unit sphere (radius 0.5), flattened a little underneath so it sits on the
        /// ground. An icosahedron split once: 80 faces.
        /// </summary>
        public static Mesh Rock(int seed)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            Icosahedron(vertices, triangles);
            Subdivide(vertices, triangles);
            for (int i = 0; i < vertices.Count; i++)
            {
                Vector3 v = vertices[i].normalized;
                float r = Mathf.Lerp(0.72f, 1f, Hash(seed, i, 7));
                v *= r * 0.5f;
                if (v.y < -0.22f) v.y = Mathf.Lerp(v.y, -0.22f, 0.7f);
                vertices[i] = v;
            }
            var mesh = new Mesh { name = "LowPolyRock" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, new Vector2[vertices.Count]);
            mesh.SetTriangles(triangles, 0);
            return Facet(mesh);
        }

        /// <summary>The narrowest a log's bark gets, as a share of its widest.</summary>
        private const float LogNarrowest = 0.82f;

        /// <summary>
        /// The mean radius of a <see cref="Log"/>, for its collider: one round the widest corners stands clear of the bark
        /// nearly everywhere, and whatever rests on it floats.
        /// </summary>
        public const float LogMeanRadius = 0.5f * (LogNarrowest + 1f) * 0.5f;

        /// <summary>
        /// A rough log that fits Unity's unit cylinder (radius 0.5, y from -1 to 1): <paramref name="sides"/> uneven
        /// facets round, <paramref name="rings"/> bands along it, each cut end capped with a sunken heartwood ring.
        /// </summary>
        public static Mesh Log(int seed, int sides = 7, int rings = 4)
        {
            sides = Mathf.Max(3, sides);
            rings = Mathf.Max(1, rings);
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            float twist = Hash(seed, 0, 11) * Mathf.PI * 2f;
            for (int r = 0; r <= rings; r++)
            {
                float y = -1f + 2f * r / rings;
                for (int s = 0; s < sides; s++)
                {
                    float a = twist + Mathf.PI * 2f * (s + (Hash(seed, r * 31 + s, 12) - 0.5f) * 0.35f) / sides;
                    float radius = 0.5f * Mathf.Lerp(LogNarrowest, 1f, Hash(seed, r * 31 + s, 13));
                    vertices.Add(new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius));
                }
            }
            for (int r = 0; r < rings; r++)
            {
                for (int s = 0; s < sides; s++)
                {
                    int a0 = r * sides + s;
                    int a1 = r * sides + (s + 1) % sides;
                    int b0 = a0 + sides;
                    int b1 = a1 + sides;
                    triangles.Add(a0); triangles.Add(b0); triangles.Add(a1);
                    triangles.Add(a1); triangles.Add(b0); triangles.Add(b1);
                }
            }
            AddLogEnd(vertices, triangles, 0, sides, -1f, false);
            AddLogEnd(vertices, triangles, rings * sides, sides, 1f, true);
            var mesh = new Mesh { name = "LowPolyLog" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, new Vector2[vertices.Count]);
            mesh.SetTriangles(triangles, 0);
            return Facet(mesh);
        }

        // An end ring inset toward the axis and a little sunk, then a fan to the centre: the cut face of a log.
        private static void AddLogEnd(List<Vector3> vertices, List<int> triangles, int ring, int sides, float y, bool top)
        {
            int inner = vertices.Count;
            float sink = top ? -0.04f : 0.04f;
            for (int s = 0; s < sides; s++)
            {
                Vector3 v = vertices[ring + s];
                vertices.Add(new Vector3(v.x * 0.7f, y + sink, v.z * 0.7f));
            }
            int centre = vertices.Count;
            vertices.Add(new Vector3(0f, y + sink * 0.5f, 0f));
            for (int s = 0; s < sides; s++)
            {
                int o0 = ring + s, o1 = ring + (s + 1) % sides;
                int i0 = inner + s, i1 = inner + (s + 1) % sides;
                if (top)
                {
                    triangles.Add(o0); triangles.Add(i0); triangles.Add(o1);
                    triangles.Add(i0); triangles.Add(i1); triangles.Add(o1);
                    triangles.Add(centre); triangles.Add(i1); triangles.Add(i0);
                }
                else
                {
                    triangles.Add(o0); triangles.Add(o1); triangles.Add(i0);
                    triangles.Add(i0); triangles.Add(o1); triangles.Add(i1);
                    triangles.Add(centre); triangles.Add(i0); triangles.Add(i1);
                }
            }
        }

        private static readonly Dictionary<PrimitiveType, Mesh> primitives = new Dictionary<PrimitiveType, Mesh>();

        /// <summary>
        /// A faceted stand-in for Unity's <paramref name="type"/> primitive, the same size, shared and made once: an
        /// 80-face ball, an 8-sided cylinder or capsule, a quad or plane as they are, the cube as it is.
        /// </summary>
        public static Mesh Primitive(PrimitiveType type)
        {
            if (primitives.TryGetValue(type, out Mesh mesh) && mesh != null) return mesh;
            switch (type)
            {
                case PrimitiveType.Sphere: mesh = Ball(); break;
                case PrimitiveType.Cylinder: mesh = Prism(8, 0f); break;
                case PrimitiveType.Capsule: mesh = Prism(8, 0.5f); break;
                default:
                {
                    GameObject temp = GameObject.CreatePrimitive(type);
                    mesh = Object.Instantiate(temp.GetComponent<MeshFilter>().sharedMesh);
                    Object.DestroyImmediate(temp);
                    break;
                }
            }
            mesh.name = "LowPoly" + type;
            mesh.hideFlags = HideFlags.DontSave;
            primitives[type] = mesh;
            return mesh;
        }

        /// <summary>
        /// A faceted light-shaft cone in a unit box: open at both ends, <paramref name="sides"/> flat faces, radius 0.5
        /// at the foot (y -0.5) narrowing to <paramref name="topRadius"/> at the top (y 0.5), where the light comes from.
        /// UV v runs 0 at the foot to 1 at the top; u goes round. Every face keeps its own flat normal.
        /// </summary>
        public static Mesh ShaftCone(int sides = 6, float topRadius = 0.22f)
        {
            sides = Mathf.Max(3, sides);
            topRadius = Mathf.Clamp(topRadius, 0.01f, 0.5f);
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            for (int k = 0; k < sides; k++)
            {
                float a0 = Mathf.PI * 2f * k / sides, a1 = Mathf.PI * 2f * (k + 1) / sides;
                Vector3 f0 = new Vector3(Mathf.Cos(a0) * 0.5f, -0.5f, Mathf.Sin(a0) * 0.5f);
                Vector3 f1 = new Vector3(Mathf.Cos(a1) * 0.5f, -0.5f, Mathf.Sin(a1) * 0.5f);
                Vector3 t0 = new Vector3(Mathf.Cos(a0) * topRadius, 0.5f, Mathf.Sin(a0) * topRadius);
                Vector3 t1 = new Vector3(Mathf.Cos(a1) * topRadius, 0.5f, Mathf.Sin(a1) * topRadius);
                Vector3 n = Vector3.Cross(t0 - f0, f1 - f0).normalized;
                if (Vector3.Dot(n, f0 + f1) < 0f) n = -n;
                int b = vertices.Count;
                vertices.Add(f0); vertices.Add(f1); vertices.Add(t1); vertices.Add(t0);
                for (int i = 0; i < 4; i++) normals.Add(n);
                float u0 = (float)k / sides, u1 = (float)(k + 1) / sides;
                uvs.Add(new Vector2(u0, 0f)); uvs.Add(new Vector2(u1, 0f)); uvs.Add(new Vector2(u1, 1f)); uvs.Add(new Vector2(u0, 1f));
                triangles.Add(b); triangles.Add(b + 3); triangles.Add(b + 1);
                triangles.Add(b + 1); triangles.Add(b + 3); triangles.Add(b + 2);
            }
            var mesh = new Mesh { name = "LowPolyShaftCone", hideFlags = HideFlags.DontSave };
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh Ball()
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            Icosahedron(vertices, triangles);
            Subdivide(vertices, triangles);
            for (int i = 0; i < vertices.Count; i++) vertices[i] = vertices[i].normalized * 0.5f;
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, new Vector2[vertices.Count]);
            mesh.SetTriangles(triangles, 0);
            return Facet(mesh);
        }

        // An upright prism of radius 0.5 from y -1 to 1; with a cap height the ends close in a two-step dome (a capsule).
        private static Mesh Prism(int sides, float cap)
        {
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            float body = 1f - cap;
            float[] ys = cap > 0f ? new[] { -1f + cap * 0.3f, -body, body, 1f - cap * 0.3f } : new[] { -1f, 1f };
            float[] rs = cap > 0f ? new[] { 0.3f, 0.5f, 0.5f, 0.3f } : new[] { 0.5f, 0.5f };
            for (int r = 0; r < ys.Length; r++)
                for (int k = 0; k < sides; k++)
                {
                    float a = Mathf.PI * 2f * k / sides;
                    vertices.Add(new Vector3(Mathf.Cos(a) * rs[r], ys[r], Mathf.Sin(a) * rs[r]));
                }
            for (int r = 0; r < ys.Length - 1; r++)
                for (int k = 0; k < sides; k++)
                {
                    int a0 = r * sides + k, a1 = r * sides + (k + 1) % sides;
                    int b0 = a0 + sides, b1 = a1 + sides;
                    triangles.Add(a0); triangles.Add(b0); triangles.Add(a1);
                    triangles.Add(a1); triangles.Add(b0); triangles.Add(b1);
                }
            int bottom = vertices.Count;
            vertices.Add(new Vector3(0f, -1f, 0f));
            int top = vertices.Count;
            vertices.Add(new Vector3(0f, 1f, 0f));
            int last = (ys.Length - 1) * sides;
            for (int k = 0; k < sides; k++)
            {
                triangles.Add(bottom); triangles.Add(k); triangles.Add((k + 1) % sides);
                triangles.Add(top); triangles.Add(last + (k + 1) % sides); triangles.Add(last + k);
            }
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, new Vector2[vertices.Count]);
            mesh.SetTriangles(triangles, 0);
            return Facet(mesh);
        }

        private static void Icosahedron(List<Vector3> vertices, List<int> triangles)
        {
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            vertices.AddRange(new[]
            {
                new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1),
            });
            // Each face's cross product points outward, which Unity draws as the front.
            triangles.AddRange(new[]
            {
                0, 11, 5, 0, 5, 1, 0, 1, 7, 0, 7, 10, 0, 10, 11,
                1, 5, 9, 5, 11, 4, 11, 10, 2, 10, 7, 6, 7, 1, 8,
                3, 9, 4, 3, 4, 2, 3, 2, 6, 3, 6, 8, 3, 8, 9,
                4, 9, 5, 2, 4, 11, 6, 2, 10, 8, 6, 7, 9, 8, 1,
            });
        }

        // Splits every triangle into four, sharing the new edge midpoints.
        private static void Subdivide(List<Vector3> vertices, List<int> triangles)
        {
            var midpoints = new Dictionary<long, int>();
            var result = new List<int>(triangles.Count * 4);
            int Mid(int a, int b)
            {
                long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                if (midpoints.TryGetValue(key, out int index)) return index;
                index = vertices.Count;
                vertices.Add((vertices[a] + vertices[b]) * 0.5f);
                midpoints[key] = index;
                return index;
            }
            for (int i = 0; i < triangles.Count; i += 3)
            {
                int a = triangles[i], b = triangles[i + 1], c = triangles[i + 2];
                int ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                result.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            triangles.Clear();
            triangles.AddRange(result);
        }

        /// <summary>A seeded value in [0, 1) for item <paramref name="index"/> and stream <paramref name="stream"/>.</summary>
        public static float Hash(int seed, int index, int stream)
        {
            unchecked
            {
                uint h = (uint)seed * 0x27D4EB2Du ^ (uint)index * 0x165667B1u ^ (uint)stream * 0x9E3779B1u;
                h ^= h >> 15;
                h *= 0x85EBCA6Bu;
                h ^= h >> 13;
                h *= 0xC2B2AE35u;
                h ^= h >> 16;
                return (h >> 8) * (1f / 16777216f);
            }
        }
    }
}
