using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Runtime meshes for a marsh's ambient life and surroundings: lily pads and their flowers, glowing fungus and
    /// bulb plants, and the outer bank that runs from the glass to the horizon. Each mesh batches every instance of one
    /// material, so the whole lot costs a handful of draw calls. Seeded, so every machine builds the same shapes.
    /// </summary>
    public static class MarshAmbientMeshes
    {
        private const int PadSegments = 18;

        // ---------- Lily pads ----------

        /// <summary>Every pad of one shade (<paramref name="dark"/> or light): flat discs with a notch, facing up.</summary>
        public static Mesh LilyPads(IReadOnlyList<MarshLilyPad> pads, bool dark)
        {
            var b = new Builder();
            for (int i = 0; i < pads.Count; i++)
            {
                MarshLilyPad pad = pads[i];
                if (pad.IsDark != dark) continue;
                // A notch of 20 to 40 degrees, fixed per pad by its size.
                float notch = 20f + Mathf.Repeat(pad.Radius * 97f, 20f);
                b.AddNotchedDisc(pad.Position, pad.Radius, pad.Yaw, notch);
            }
            return b.ToMesh(dark ? "LilyPadsDark" : "LilyPads");
        }

        /// <summary>The flowers on pads that have one: <paramref name="hearts"/> picks the yellow centres, else the petals.</summary>
        public static Mesh LilyFlowers(IReadOnlyList<MarshLilyPad> pads, bool hearts)
        {
            var b = new Builder();
            for (int i = 0; i < pads.Count; i++)
            {
                MarshLilyPad pad = pads[i];
                if (!pad.HasFlower) continue;
                // Off the pad's centre, away from its notch.
                float yaw = (pad.Yaw + 180f) * Mathf.Deg2Rad;
                Vector3 c = pad.Position + new Vector3(Mathf.Cos(yaw), 0f, Mathf.Sin(yaw)) * (pad.Radius * 0.25f);
                Quaternion turn = Quaternion.Euler(0f, pad.Yaw, 0f);
                if (hearts) b.AddPrism(c + Vector3.up * 0.04f, turn, 6, 0.06f, 0.045f, 0.07f, true);
                else b.AddPrism(c, turn, 6, 0.2f, 0.11f, 0.1f, true);
            }
            return b.ToMesh(hearts ? "LilyHearts" : "LilyFlowers");
        }

        // ---------- Glow ----------

        /// <summary>
        /// The fungus clusters among <paramref name="spots"/>: their pale stems, or (<paramref name="caps"/>) their glowing
        /// caps. Stems and caps come from the same seeded draws, so they always line up.
        /// </summary>
        public static Mesh Fungus(IReadOnlyList<MarshGlowSpot> spots, int seed, bool caps)
        {
            var b = new Builder();
            for (int s = 0; s < spots.Count; s++)
            {
                if (spots[s].Kind != MarshGlowKind.Fungus) continue;
                var rng = new SeededNpcRandom(unchecked(seed * 131 + s * 977 + 17));
                int count = 3 + (int)(rng.NextUnitFloat() * 4f);
                for (int i = 0; i < count; i++)
                {
                    float a = rng.NextUnitFloat() * Mathf.PI * 2f;
                    float d = rng.NextUnitFloat() * 0.7f;
                    Vector3 p = spots[s].Position + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                    float h = 0.15f + rng.NextUnitFloat() * 0.35f;
                    float r = 0.14f + rng.NextUnitFloat() * 0.2f;
                    Quaternion tilt = Quaternion.Euler(0f, rng.NextUnitFloat() * 360f, 0f) * Quaternion.Euler(rng.NextUnitFloat() * 12f, 0f, 0f);
                    if (caps) b.AddPrism(p + tilt * (Vector3.up * h), tilt, 8, r, 0.03f, r * 0.55f, false, capBottom: true);
                    else b.AddPrism(p, tilt, 6, r * 0.28f, r * 0.22f, h, false);
                }
            }
            return b.ToMesh(caps ? "GlowFungusCaps" : "GlowFungusStems");
        }

        /// <summary>The bulb plants among <paramref name="spots"/>: thin stems, or (<paramref name="heads"/>) their glowing bulbs.</summary>
        public static Mesh Bulbs(IReadOnlyList<MarshGlowSpot> spots, int seed, bool heads)
        {
            var b = new Builder();
            for (int s = 0; s < spots.Count; s++)
            {
                if (spots[s].Kind != MarshGlowKind.Bulb) continue;
                var rng = new SeededNpcRandom(unchecked(seed * 137 + s * 983 + 29));
                int count = 3 + (int)(rng.NextUnitFloat() * 3f);
                for (int i = 0; i < count; i++)
                {
                    float a = rng.NextUnitFloat() * Mathf.PI * 2f;
                    float d = rng.NextUnitFloat() * 0.8f;
                    Vector3 p = spots[s].Position + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d);
                    float h = 0.4f + rng.NextUnitFloat() * 0.6f;
                    Quaternion bend = Quaternion.Euler(0f, rng.NextUnitFloat() * 360f, 0f) * Quaternion.Euler(8f + rng.NextUnitFloat() * 14f, 0f, 0f);
                    float size = 0.12f + rng.NextUnitFloat() * 0.06f;
                    if (heads) b.AddDiamond(p + bend * (Vector3.up * h), size * 0.5f, 8);
                    else b.AddPrism(p, bend, 4, 0.025f, 0.015f, h, false);
                }
            }
            return b.ToMesh(heads ? "GlowBulbs" : "GlowBulbStems");
        }

        // ---------- Outer bank ----------

        /// <summary>
        /// The ground outside the glass: starts exactly on the edge of <paramref name="field"/> (same heights, so there is
        /// no seam or gap for light to show through), rises over <paramref name="rise"/> metres to a gentle bank of
        /// <paramref name="height"/>, and runs flat out to <paramref name="reach"/> metres, where the fog has it. The
        /// inside of the field is left open. UVs are world metres over <paramref name="metresPerUv"/>.
        /// </summary>
        public static Mesh OuterBank(MarshHeightField field, float rise, float height, float reach, float metresPerUv)
        {
            rise = Mathf.Max(0.5f, rise);
            reach = Mathf.Max(rise + 1f, reach);
            float[] offsets = BankOffsets(rise, reach);
            float xMin = field.Origin.x;
            float zMin = field.Origin.y;
            float xMax = xMin + (field.CountX - 1) * field.Spacing;
            float zMax = zMin + (field.CountZ - 1) * field.Spacing;

            int side = offsets.Length - 1; // outer columns on each side (offset 0 is the field's own edge)
            int nx = field.CountX + side * 2;
            int nz = field.CountZ + side * 2;
            var vertices = new Vector3[nx * nz];
            var uv = new Vector2[vertices.Length];
            float uvScale = 1f / Mathf.Max(0.01f, metresPerUv);
            for (int r = 0; r < nz; r++)
            {
                Axis(r, side, field.CountZ, zMin, zMax, field.Spacing, offsets, out float z, out int iz, out float pastZ);
                for (int c = 0; c < nx; c++)
                {
                    Axis(c, side, field.CountX, xMin, xMax, field.Spacing, offsets, out float x, out int ix, out float pastX);
                    float past = Mathf.Max(pastX, pastZ);
                    float edge = field[ix, iz];
                    float y = edge;
                    if (past > 0f)
                    {
                        // A slow wobble so the bank top is no ruler line.
                        float wobble = 1f + 0.15f * Mathf.Sin(x * 0.11f + z * 0.07f) * Mathf.Sin(z * 0.05f - x * 0.03f);
                        float s = Mathf.Clamp01(past / rise);
                        y = Mathf.Lerp(edge, height * wobble, s * s * (3f - 2f * s));
                    }
                    int i = r * nx + c;
                    vertices[i] = new Vector3(x, y, z);
                    uv[i] = new Vector2(x * uvScale, z * uvScale);
                }
            }

            var triangles = new List<int>((nx - 1) * (nz - 1) * 6);
            for (int r = 0; r < nz - 1; r++)
            {
                bool innerRow = r >= side && r < side + field.CountZ - 1;
                for (int c = 0; c < nx - 1; c++)
                {
                    bool innerColumn = c >= side && c < side + field.CountX - 1;
                    if (innerRow && innerColumn) continue; // the marsh itself
                    int i = r * nx + c;
                    // Clockwise seen from above, so the face points up, as on the marsh ground.
                    triangles.Add(i); triangles.Add(i + nx); triangles.Add(i + 1);
                    triangles.Add(i + 1); triangles.Add(i + nx); triangles.Add(i + nx + 1);
                }
            }

            var mesh = new Mesh { name = "OuterBank", indexFormat = IndexFormat.UInt32 };
            mesh.vertices = vertices;
            mesh.uv = uv;
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Distances out from the glass for the bank's rings: even steps up the rise, then wider and wider.</summary>
        private static float[] BankOffsets(float rise, float reach)
        {
            const int RiseSteps = 8;
            const int FarSteps = 8;
            var offsets = new float[RiseSteps + FarSteps + 1];
            for (int k = 0; k <= RiseSteps; k++) offsets[k] = rise * k / RiseSteps;
            float ratio = Mathf.Pow(reach / rise, 1f / FarSteps);
            for (int k = 1; k <= FarSteps; k++) offsets[RiseSteps + k] = rise * Mathf.Pow(ratio, k);
            offsets[offsets.Length - 1] = reach;
            return offsets;
        }

        // One grid line of the bank along one axis: its coordinate, the field index whose edge height it takes, and how
        // far past the field it is.
        private static void Axis(int index, int side, int count, float min, float max, float spacing, float[] offsets,
                                 out float coord, out int fieldIndex, out float past)
        {
            if (index < side)
            {
                past = offsets[side - index];
                coord = min - past;
                fieldIndex = 0;
            }
            else if (index < side + count)
            {
                fieldIndex = index - side;
                coord = min + fieldIndex * spacing;
                past = 0f;
            }
            else
            {
                past = offsets[index - side - count + 1];
                coord = max + past;
                fieldIndex = count - 1;
            }
        }

        // ---------- Building ----------

        private sealed class Builder
        {
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<int> triangles = new List<int>();

            public void AddNotchedDisc(Vector3 centre, float radius, float yawDegrees, float notchDegrees)
            {
                int start = vertices.Count;
                // Style B: a shallow cone with a ridged rim, so the faceted pad catches the light in wedges.
                vertices.Add(centre + Vector3.up * (radius * 0.06f));
                float yaw = yawDegrees * Mathf.Deg2Rad;
                float gap = notchDegrees * Mathf.Deg2Rad;
                float sweep = Mathf.PI * 2f - gap;
                for (int k = 0; k <= PadSegments; k++)
                {
                    float a = yaw + gap * 0.5f + sweep * k / PadSegments;
                    float ridge = (k % 2 == 0 ? 0.02f : -0.01f) * radius;
                    vertices.Add(centre + new Vector3(Mathf.Cos(a) * radius, ridge, Mathf.Sin(a) * radius));
                }
                for (int k = 0; k < PadSegments; k++)
                {
                    // Angles grow counter-clockwise seen from above; centre, next, this keeps the face up.
                    triangles.Add(start); triangles.Add(start + k + 2); triangles.Add(start + k + 1);
                }
            }

            /// <summary>A tapered prism standing on <paramref name="foot"/> along <paramref name="turn"/>'s up, optionally capped.</summary>
            public void AddPrism(Vector3 foot, Quaternion turn, int sides, float bottomRadius, float topRadius, float height, bool capTop,
                                 bool capBottom = false)
            {
                int start = vertices.Count;
                for (int k = 0; k < sides; k++)
                {
                    float a = Mathf.PI * 2f * k / sides;
                    var dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                    vertices.Add(foot + turn * (dir * bottomRadius));
                    vertices.Add(foot + turn * (dir * topRadius + Vector3.up * height));
                }
                for (int k = 0; k < sides; k++)
                {
                    int a0 = start + k * 2;
                    int a1 = start + ((k + 1) % sides) * 2;
                    triangles.Add(a0); triangles.Add(a0 + 1); triangles.Add(a1);
                    triangles.Add(a1); triangles.Add(a0 + 1); triangles.Add(a1 + 1);
                }
                if (capTop)
                {
                    int top = vertices.Count;
                    vertices.Add(foot + turn * (Vector3.up * height));
                    for (int k = 0; k < sides; k++)
                    {
                        int a0 = start + k * 2 + 1;
                        int a1 = start + ((k + 1) % sides) * 2 + 1;
                        triangles.Add(top); triangles.Add(a1); triangles.Add(a0);
                    }
                }
                if (capBottom)
                {
                    int bottom = vertices.Count;
                    vertices.Add(foot);
                    for (int k = 0; k < sides; k++)
                    {
                        int a0 = start + k * 2;
                        int a1 = start + ((k + 1) % sides) * 2;
                        triangles.Add(bottom); triangles.Add(a0); triangles.Add(a1);
                    }
                }
            }

            /// <summary>A small double cone: a cheap round-looking bulb.</summary>
            public void AddDiamond(Vector3 centre, float radius, int sides)
            {
                int start = vertices.Count;
                vertices.Add(centre + Vector3.up * radius);
                vertices.Add(centre - Vector3.up * radius);
                for (int k = 0; k < sides; k++)
                {
                    float a = Mathf.PI * 2f * k / sides;
                    vertices.Add(centre + new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
                }
                for (int k = 0; k < sides; k++)
                {
                    int a0 = start + 2 + k;
                    int a1 = start + 2 + (k + 1) % sides;
                    triangles.Add(start); triangles.Add(a1); triangles.Add(a0);
                    triangles.Add(start + 1); triangles.Add(a0); triangles.Add(a1);
                }
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = name, indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
                mesh.SetVertices(vertices);
                // Flat-coloured materials; zero UVs keep any texture they carry at one steady texel.
                mesh.SetUVs(0, new List<Vector2>(new Vector2[vertices.Count]));
                mesh.SetTriangles(triangles, 0);
                // Style B: every face flat shaded.
                return LowPolyMesh.Facet(mesh);
            }
        }
    }
}
