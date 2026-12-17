using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Low-poly meshes for the marsh's broad leaves, drawn with the WindFoliage shader: uv.y runs 0 at the plant's base
    /// to 1 at the top of its canopy (how far the wind bends it) and uv.x is a random phase per leaf. Plants are built at
    /// size 1 with their base at the origin (the ground for a skunk cabbage, the water for an arrowhead); scale the
    /// transform by <see cref="MarshShelterPlant.Size"/>. Leaves are two-sided thin shells, so back-face culling is fine.
    /// </summary>
    public static class ShelterPlantMeshes
    {
        private const int Stations = 6;

        /// <summary>A whole plant of <paramref name="kind"/>; <paramref name="seed"/> varies its leaves.</summary>
        public static Mesh Plant(MarshShelterPlantKind kind, int seed)
        {
            var b = new Builder(MarshShelters.CanopyHeight(kind, 1f));
            var rng = new SeededNpcRandom(seed);
            if (kind == MarshShelterPlantKind.Arrowhead) BuildArrowhead(b, rng);
            else BuildSkunkCabbage(b, rng);
            return b.ToMesh(kind == MarshShelterPlantKind.Arrowhead ? "Arrowhead" : "SkunkCabbage");
        }

        /// <summary>
        /// One fern frond in a unit box along +Z (-0.5 to 0.5), the shape a flattened sphere primitive had, so it can take
        /// that primitive's place and scale. uv.y runs from <paramref name="uvFrom"/> at its base to <paramref name="uvTo"/>.
        /// </summary>
        public static Mesh Frond(float uvFrom, float uvTo, float phase)
        {
            var b = new Builder(1f);
            b.FlatLeaf(uvFrom, uvTo, phase);
            return b.ToMesh("FernFrond");
        }

        private static void BuildSkunkCabbage(Builder b, INpcRandom rng)
        {
            // A rosette of big oval leaves rising steeply from the middle and arching out.
            int leaves = 6 + (int)(rng.NextUnitFloat() * 3f);
            for (int i = 0; i < leaves; i++)
            {
                float yaw = (i + rng.NextUnitFloat() * 0.5f) * 360f / leaves;
                float length = Mathf.Lerp(0.9f, 1.1f, rng.NextUnitFloat());
                float rise = Mathf.Lerp(65f, 78f, rng.NextUnitFloat());
                float droop = Mathf.Lerp(40f, 55f, rng.NextUnitFloat());
                b.Leaf(new Vector3(0f, 0.02f, 0f), yaw, rise, droop, length, 0.3f, LeafShape.Oval, rng.NextUnitFloat());
            }
            // A short hooded spathe in the heart of the plant.
            b.Leaf(Vector3.zero, rng.NextUnitFloat() * 360f, 88f, 30f, 0.35f, 0.12f, LeafShape.Oval, rng.NextUnitFloat());
        }

        private static void BuildArrowhead(Builder b, INpcRandom rng)
        {
            // Stalks rise out of the water, leaning out a little; each carries an arrow-shaped blade with two back lobes.
            int leaves = 4 + (int)(rng.NextUnitFloat() * 3f);
            for (int i = 0; i < leaves; i++)
            {
                float yaw = (i + rng.NextUnitFloat() * 0.6f) * 360f / leaves;
                float stalk = Mathf.Lerp(0.38f, 0.5f, rng.NextUnitFloat());
                float lean = Mathf.Lerp(0.08f, 0.22f, rng.NextUnitFloat());
                Vector3 dir = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                Vector3 top = dir * lean + Vector3.up * stalk;
                float phase = rng.NextUnitFloat();
                b.Stalk(new Vector3(0f, -0.4f, 0f), top, 0.018f, phase);
                float rise = Mathf.Lerp(45f, 60f, rng.NextUnitFloat());
                b.Leaf(top, yaw, rise, 25f, 0.42f, 0.2f, LeafShape.Arrow, phase);
                // Back lobes hang down behind the blade, splayed either side.
                b.Leaf(top, yaw + 180f - 28f, -20f, 15f, 0.2f, 0.09f, LeafShape.Arrow, phase);
                b.Leaf(top, yaw + 180f + 28f, -20f, 15f, 0.2f, 0.09f, LeafShape.Arrow, phase);
            }
        }

        private enum LeafShape
        {
            Oval,
            Arrow,
        }

        private sealed class Builder
        {
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Vector3> normals = new List<Vector3>();
            private readonly List<Vector2> uvs = new List<Vector2>();
            private readonly List<int> triangles = new List<int>();
            private readonly float canopyHeight;

            public Builder(float canopyHeight)
            {
                this.canopyHeight = Mathf.Max(0.01f, canopyHeight);
            }

            /// <summary>
            /// A leaf from <paramref name="foot"/>, heading out along <paramref name="yaw"/>, pitched up by
            /// <paramref name="rise"/> degrees at its base and curling down by <paramref name="droop"/> degrees by its tip.
            /// </summary>
            public void Leaf(Vector3 foot, float yaw, float rise, float droop, float length, float width, LeafShape shape, float phase)
            {
                Quaternion turn = Quaternion.Euler(0f, yaw, 0f);
                Vector3 side = turn * Vector3.right;
                var spine = new Vector3[Stations + 1];
                var up = new Vector3[Stations + 1];
                Vector3 p = foot;
                for (int k = 0; k <= Stations; k++)
                {
                    float s = (float)k / Stations;
                    Quaternion pitch = turn * Quaternion.Euler(-(rise - droop * s), 0f, 0f);
                    spine[k] = p;
                    up[k] = pitch * Vector3.up;
                    p += pitch * Vector3.forward * (length / Stations);
                }

                var left = new Vector3[Stations + 1];
                var middle = new Vector3[Stations + 1];
                var right = new Vector3[Stations + 1];
                for (int k = 0; k <= Stations; k++)
                {
                    float s = (float)k / Stations;
                    float w = width * Width(shape, s);
                    left[k] = spine[k] - side * w;
                    right[k] = spine[k] + side * w;
                    // A shallow cup along the midrib, so the leaf catches the light like a real one.
                    middle[k] = spine[k] - up[k] * (w * 0.15f);
                }
                Shell(left, middle, right, up, phase, -1f, -1f);
            }

            /// <summary>The fern frond: an oval along +Z in the unit box, uv.y from <paramref name="from"/> to <paramref name="to"/>.</summary>
            public void FlatLeaf(float from, float to, float phase)
            {
                var left = new Vector3[Stations + 1];
                var middle = new Vector3[Stations + 1];
                var right = new Vector3[Stations + 1];
                var up = new Vector3[Stations + 1];
                for (int k = 0; k <= Stations; k++)
                {
                    float s = (float)k / Stations;
                    float w = 0.5f * Width(LeafShape.Oval, s);
                    float z = s - 0.5f;
                    left[k] = new Vector3(-w, 0f, z);
                    right[k] = new Vector3(w, 0f, z);
                    middle[k] = new Vector3(0f, 0.5f * Width(LeafShape.Oval, s), z);
                    up[k] = Vector3.up;
                }
                Shell(left, middle, right, up, phase, from, to);
            }

            /// <summary>A thin square stalk; below the base (under water) it does not sway.</summary>
            public void Stalk(Vector3 from, Vector3 to, float radius, float phase)
            {
                Vector3 axis = (to - from).normalized;
                Vector3 a = Vector3.Cross(axis, Vector3.forward).sqrMagnitude > 1e-4f
                    ? Vector3.Cross(axis, Vector3.forward).normalized
                    : Vector3.right;
                Vector3 c = Vector3.Cross(axis, a);
                Vector3[] around = { a, c, -a, -c };
                for (int i = 0; i < 4; i++)
                {
                    Vector3 n0 = around[i];
                    Vector3 n1 = around[(i + 1) % 4];
                    Vector3 normal = (n0 + n1).normalized;
                    int start = vertices.Count;
                    Add(from + n0 * radius, normal, phase);
                    Add(from + n1 * radius, normal, phase);
                    Add(to + n1 * radius, normal, phase);
                    Add(to + n0 * radius, normal, phase);
                    triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
                    triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
                }
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name };
                mesh.SetVertices(vertices);
                mesh.SetNormals(normals);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
                mesh.RecalculateBounds();
                return mesh;
            }

            // Two faces, each three columns (edge, midrib, edge) by Stations rows. The top face winds one way with the
            // leaf's normal, the bottom the other way with it flipped. uv.y follows height, or runs from uvFrom to uvTo
            // along the leaf when those are given (not negative).
            private void Shell(Vector3[] left, Vector3[] middle, Vector3[] right, Vector3[] up, float phase, float uvFrom, float uvTo)
            {
                for (int face = 0; face < 2; face++)
                {
                    float sign = face == 0 ? 1f : -1f;
                    int start = vertices.Count;
                    for (int k = 0; k <= Stations; k++)
                    {
                        Vector3 n = up[k] * sign;
                        float along = uvFrom < 0f ? -1f : Mathf.Lerp(uvFrom, uvTo, (float)k / Stations);
                        Add(left[k], n, phase, along);
                        Add(middle[k], n, phase, along);
                        Add(right[k], n, phase, along);
                    }
                    for (int k = 0; k < Stations; k++)
                    {
                        int row = start + k * 3;
                        int next = row + 3;
                        for (int col = 0; col < 2; col++)
                        {
                            int a = row + col, b = row + col + 1, c = next + col, d = next + col + 1;
                            if (face == 0)
                            {
                                triangles.Add(a); triangles.Add(c); triangles.Add(b);
                                triangles.Add(b); triangles.Add(c); triangles.Add(d);
                            }
                            else
                            {
                                triangles.Add(a); triangles.Add(b); triangles.Add(c);
                                triangles.Add(b); triangles.Add(d); triangles.Add(c);
                            }
                        }
                    }
                }
            }

            /// <param name="along">uv.y to use; negative means "by height over the canopy".</param>
            private void Add(Vector3 position, Vector3 normal, float phase, float along = -1f)
            {
                vertices.Add(position);
                normals.Add(normal);
                uvs.Add(new Vector2(phase, along >= 0f ? along : Mathf.Clamp01(position.y / canopyHeight)));
            }

            private static float Width(LeafShape shape, float s)
            {
                if (shape == LeafShape.Arrow) return Mathf.Pow(1f - s, 0.9f);
                return Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Clamp01(s * 0.92f + 0.04f)), 0.75f);
            }
        }
    }
}
