using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Builds one ring of distant scenery as a flat silhouette mesh around the origin, at radius 1 (scale it to the
    /// real distance). Heights are angles above the horizon, so a layer looks the same size at any distance. uv.y is
    /// 0 at ground level and below, rising to 1 at the layer's tallest point: the shader fades the base into the haze.
    /// </summary>
    public static class HorizonMeshes
    {
        private const int RingSegments = 180;
        // The skirt runs this far below the ground (share of the radius), so no gap shows under a high camera.
        private const float SkirtDepth = 0.12f;

        public static Mesh Build(MarshSkySettings.HorizonLayer layer)
        {
            var builder = new Builder(Height(Mathf.Max(layer.maxHeight, layer.minHeight)) * BigTreeScale(layer));
            var rng = new System.Random(layer.seed);
            float lo = Mathf.Min(layer.minHeight, layer.maxHeight);
            float hi = Mathf.Max(layer.minHeight, layer.maxHeight);
            float[] phases = RandomPhases(rng);

            if (layer.style == MarshSkySettings.HorizonStyle.Hills)
            {
                builder.Ring(RingSegments, a => Height(Mathf.Lerp(lo, hi, Profile(a, phases))));
            }
            else
            {
                // A low wooded band, with crowns standing out of it.
                builder.Ring(RingSegments, a => Height(Mathf.Lerp(lo, Mathf.Lerp(lo, hi, 0.45f), Profile(a, phases))));
                AddTrees(builder, layer, rng, lo, hi);
            }

            return builder.ToMesh(layer.name);
        }

        /// <summary>A flat disc of radius 1 facing up, for the far plain under the fog.</summary>
        public static Mesh GroundDisc(int segments = 64)
        {
            var vertices = new Vector3[segments + 1];
            var triangles = new int[segments * 3];
            vertices[0] = Vector3.zero;
            for (int i = 0; i < segments; i++)
            {
                float a = i * Mathf.PI * 2f / segments;
                vertices[i + 1] = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                triangles[i * 3] = 0;
                triangles[i * 3 + 1] = i + 1;
                triangles[i * 3 + 2] = (i + 1) % segments + 1;
            }
            var normals = new Vector3[vertices.Length];
            for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
            var mesh = new Mesh { name = "Horizon ground", vertices = vertices, triangles = triangles, normals = normals };
            mesh.uv = new Vector2[vertices.Length];
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>Big lone trees stand much taller than the rest of their layer.</summary>
        private static float BigTreeScale(MarshSkySettings.HorizonLayer layer) =>
            layer.style == MarshSkySettings.HorizonStyle.Treeline && layer.bigTrees > 0 ? 2.6f : 1f;

        private static float Height(float degrees) => Mathf.Tan(Mathf.Clamp(degrees, 0f, 60f) * Mathf.Deg2Rad);

        // A smooth, seamless 0..1 skyline: sines with whole-number frequencies wrap cleanly round the circle.
        private static readonly int[] Frequencies = { 2, 3, 5, 8, 13, 21 };

        private static float[] RandomPhases(System.Random rng)
        {
            var phases = new float[Frequencies.Length];
            for (int i = 0; i < phases.Length; i++) phases[i] = (float)rng.NextDouble() * Mathf.PI * 2f;
            return phases;
        }

        private static float Profile(float angle, float[] phases)
        {
            float sum = 0f, amplitude = 1f, total = 0f;
            for (int i = 0; i < Frequencies.Length; i++)
            {
                sum += Mathf.Sin(angle * Frequencies[i] + phases[i]) * amplitude;
                total += amplitude;
                amplitude *= 0.55f;
            }
            float n = Mathf.Clamp01(sum / total * 0.5f + 0.5f);
            return Mathf.SmoothStep(0f, 1f, n);
        }

        private static void AddTrees(Builder builder, MarshSkySettings.HorizonLayer layer, System.Random rng, float lo, float hi)
        {
            int count = Mathf.RoundToInt(layer.treeDensity * 36f);
            float step = Mathf.PI * 2f / Mathf.Max(1, count);
            for (int i = 0; i < count; i++)
            {
                float angle = (i + (float)rng.NextDouble() * 0.9f) * step;
                float height = Height(Mathf.Lerp(lo, hi, Mathf.Pow((float)rng.NextDouble(), 0.8f)));
                if (rng.NextDouble() < layer.coniferShare) Conifer(builder, angle, height, rng);
                else Broadleaf(builder, angle, height, rng);
            }

            // A few big lone trees, spread well apart round the horizon.
            float start = (float)rng.NextDouble() * Mathf.PI * 2f;
            for (int i = 0; i < layer.bigTrees; i++)
            {
                float angle = start + i * Mathf.PI * 2f / layer.bigTrees + ((float)rng.NextDouble() - 0.5f) * 0.6f;
                BigTree(builder, angle, Height(hi * (2.1f + (float)rng.NextDouble() * 0.5f)), rng);
            }
        }

        private static void Conifer(Builder b, float angle, float h, System.Random rng)
        {
            float w = h * (0.22f + (float)rng.NextDouble() * 0.08f);
            // Three stacked tiers read as a fir rather than a cone.
            for (int tier = 0; tier < 3; tier++)
            {
                float bottom = h * (0.15f + tier * 0.25f);
                float top = h * (0.55f + tier * 0.225f);
                float half = w * (1f - tier * 0.25f);
                b.Triangle(angle, new Vector2(-half, bottom), new Vector2(0f, top), new Vector2(half, bottom));
            }
            b.Quad(angle, -w * 0.08f, w * 0.08f, 0f, h * 0.2f);
        }

        private static void Broadleaf(Builder b, float angle, float h, System.Random rng)
        {
            float r = h * (0.26f + (float)rng.NextDouble() * 0.08f);
            float cy = h - r;
            b.Quad(angle, -r * 0.12f, r * 0.12f, 0f, cy);
            b.Disc(angle, new Vector2(0f, cy), r, 12);
            b.Disc(angle, new Vector2(-r * 0.55f, cy - r * 0.3f), r * 0.7f, 10);
            b.Disc(angle, new Vector2(r * 0.55f, cy - r * 0.25f), r * 0.72f, 10);
        }

        // A wide old tree: thick trunk, a couple of limbs and a broad, lumpy crown.
        private static void BigTree(Builder b, float angle, float h, System.Random rng)
        {
            float spread = h * 0.62f;
            float crownBase = h * 0.42f;
            b.Quad(angle, -h * 0.035f, h * 0.035f, 0f, crownBase + h * 0.1f);
            b.Triangle(angle, new Vector2(-h * 0.03f, crownBase * 0.7f), new Vector2(-spread * 0.45f, crownBase + h * 0.12f),
                new Vector2(0f, crownBase * 0.95f));
            b.Triangle(angle, new Vector2(h * 0.03f, crownBase * 0.75f), new Vector2(0f, crownBase), new Vector2(spread * 0.42f, crownBase + h * 0.1f));
            for (int i = 0; i < 9; i++)
            {
                float x = ((float)rng.NextDouble() * 2f - 1f) * spread * 0.42f;
                float edge = 1f - Mathf.Abs(x) / (spread * 0.5f);
                float r = h * (0.13f + (float)rng.NextDouble() * 0.08f);
                float y = crownBase + h * 0.12f + edge * h * 0.22f + (float)rng.NextDouble() * h * 0.08f;
                b.Disc(angle, new Vector2(x, Mathf.Min(y, h - r)), r, 12);
            }
            b.Disc(angle, new Vector2(0f, h - h * 0.17f), h * 0.17f, 12);
        }

        private sealed class Builder
        {
            private readonly List<Vector3> vertices = new List<Vector3>();
            private readonly List<Vector2> uvs = new List<Vector2>();
            private readonly List<int> triangles = new List<int>();
            private readonly float top;

            public Builder(float top) => this.top = Mathf.Max(top, 0.001f);

            public void Ring(int segments, System.Func<float, float> heightAt)
            {
                int start = vertices.Count;
                for (int i = 0; i <= segments; i++)
                {
                    float a = i * Mathf.PI * 2f / segments;
                    var p = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    Add(p + Vector3.down * SkirtDepth);
                    Add(p + Vector3.up * heightAt(a));
                }
                for (int i = 0; i < segments; i++)
                {
                    int v = start + i * 2;
                    triangles.AddRange(new[] { v, v + 1, v + 2, v + 2, v + 1, v + 3 });
                }
            }

            public void Triangle(float angle, Vector2 a, Vector2 b, Vector2 c)
            {
                int start = vertices.Count;
                Add(Place(angle, a));
                Add(Place(angle, b));
                Add(Place(angle, c));
                triangles.AddRange(new[] { start, start + 1, start + 2 });
            }

            public void Quad(float angle, float left, float right, float bottom, float topY)
            {
                int start = vertices.Count;
                Add(Place(angle, new Vector2(left, bottom)));
                Add(Place(angle, new Vector2(left, topY)));
                Add(Place(angle, new Vector2(right, bottom)));
                Add(Place(angle, new Vector2(right, topY)));
                triangles.AddRange(new[] { start, start + 1, start + 2, start + 2, start + 1, start + 3 });
            }

            public void Disc(float angle, Vector2 centre, float radius, int segments)
            {
                int start = vertices.Count;
                Add(Place(angle, centre));
                for (int i = 0; i <= segments; i++)
                {
                    float a = i * Mathf.PI * 2f / segments;
                    Add(Place(angle, centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * radius));
                }
                for (int i = 0; i < segments; i++) triangles.AddRange(new[] { start, start + 1 + i, start + 2 + i });
            }

            // A point on the flat plane that touches the ring at this angle, facing the centre.
            private static Vector3 Place(float angle, Vector2 p)
            {
                var onRing = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                var tangent = new Vector3(Mathf.Cos(angle), 0f, -Mathf.Sin(angle));
                return onRing + tangent * p.x + Vector3.up * p.y;
            }

            private void Add(Vector3 p)
            {
                vertices.Add(p);
                uvs.Add(new Vector2(0f, Mathf.Clamp01(p.y / top)));
            }

            public Mesh ToMesh(string name)
            {
                var mesh = new Mesh { name = "Horizon " + name };
                mesh.SetVertices(vertices);
                mesh.SetUVs(0, uvs);
                mesh.SetTriangles(triangles, 0);
                // Flat silhouettes are unlit; a constant normal keeps the mesh valid for any pass that wants one.
                var normals = new Vector3[vertices.Count];
                for (int i = 0; i < normals.Length; i++) normals[i] = Vector3.up;
                mesh.normals = normals;
                mesh.RecalculateBounds();
                return mesh;
            }
        }
    }
}
