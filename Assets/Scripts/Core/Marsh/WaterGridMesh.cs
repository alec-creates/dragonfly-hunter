using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Pond water as a clipped, uniform planar grid: square cells laid over the pond and kept where they touch the
    /// water, with the grid corners that fall outside pulled in onto the shoreline. Every vertex shares one upward
    /// normal and one tangent (<see cref="Tangent"/>) and UVs run straight across the grid, so the surface has no
    /// centre point, no radial spokes and no seams for lighting to catch on (the old triangle fan's centre vertex made
    /// the ponds look sliced like a pizza).
    /// Vertex colour alpha is how far in from the shore each vertex is: 0 on the shoreline to 1 at the centre. The
    /// MarshWater shader fades the edge into the mud and deepens the tint with it.
    /// </summary>
    public static class WaterGridMesh
    {
        /// <summary>The one tangent every water vertex carries: along world X, right-handed.</summary>
        public static readonly Vector4 Tangent = new Vector4(1f, 0f, 0f, 1f);

        /// <summary>Metres per grid cell on generated ponds.</summary>
        public const float PondCellSize = 0.8f;

        // Smaller triangles than this (in squared cell units) are slivers left where two pulled corners met; dropped.
        private const float MinCellArea = 0.02f;

        /// <summary>
        /// A round disc of diameter 1 at y 0 centred on the origin, for scaling to each hand-placed pond.
        /// <paramref name="cellsAcross"/> grid cells span its diameter.
        /// </summary>
        public static Mesh Disc(int cellsAcross)
        {
            return Build("WaterDisc", Vector2.zero, 0.5f, 0f, 1f / Mathf.Max(2, cellsAcross), _ => 0.5f);
        }

        /// <summary>A generated pond's flat water at height <paramref name="y"/>, following its wobbly shoreline.</summary>
        public static Mesh Pond(MarshPond pond, float y, float cellSize = PondCellSize)
        {
            if (pond.Outline.Count < 3)
                return Build("GeneratedPond", pond.Center, pond.Radius, y, cellSize, _ => pond.Radius);
            return Build("GeneratedPond", pond.Center, pond.OuterRadius, y, cellSize,
                dir => MarshLayoutQueries.ShoreDistance(pond, dir));
        }

        /// <summary>
        /// The shared grid builder. <paramref name="shore"/> gives the shoreline's distance from <paramref name="center"/>
        /// along a unit X/Z direction; no shoreline point may be farther than <paramref name="outerRadius"/>.
        /// </summary>
        private static Mesh Build(string name, Vector2 center, float outerRadius, float y, float cellSize, Func<Vector2, float> shore)
        {
            cellSize = Mathf.Max(0.01f, cellSize);
            int cells = Mathf.Max(2, Mathf.CeilToInt(outerRadius * 2f / cellSize));
            float half = cells * cellSize * 0.5f;
            Vector2 origin = center - new Vector2(half, half);
            int side = cells + 1;

            // Every grid corner: where it sits once pulled inside the shore, and how far in it is.
            var corner = new Vector2[side * side];
            var inside = new float[side * side];
            var wet = new bool[side * side];
            for (int j = 0; j < side; j++)
            {
                for (int i = 0; i < side; i++)
                {
                    int k = j * side + i;
                    Vector2 p = origin + new Vector2(i * cellSize, j * cellSize);
                    Vector2 d = p - center;
                    float dist = d.magnitude;
                    if (dist < 1e-5f)
                    {
                        corner[k] = p;
                        inside[k] = 1f;
                        wet[k] = true;
                        continue;
                    }
                    Vector2 dir = d / dist;
                    float reach = Mathf.Max(1e-4f, shore(dir));
                    float f = dist / reach;
                    wet[k] = f < 1f;
                    corner[k] = f <= 1f ? p : center + dir * reach;
                    inside[k] = 1f - Mathf.Min(f, 1f);
                }
            }

            var remap = new int[side * side];
            for (int k = 0; k < remap.Length; k++) remap[k] = -1;
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            float minArea = MinCellArea * cellSize * cellSize;

            int Vertex(int k)
            {
                if (remap[k] < 0)
                {
                    remap[k] = vertices.Count;
                    vertices.Add(new Vector3(corner[k].x, y, corner[k].y));
                }
                return remap[k];
            }

            void Triangle(int a, int b, int c)
            {
                Vector2 pa = corner[a], pb = corner[b], pc = corner[c];
                // Clockwise seen from above faces up; cross < 0 here. Folded or sliver triangles are left out.
                float cross = (pb.x - pa.x) * (pc.y - pa.y) - (pb.y - pa.y) * (pc.x - pa.x);
                if (-cross * 0.5f < minArea) return;
                triangles.Add(Vertex(a)); triangles.Add(Vertex(b)); triangles.Add(Vertex(c));
            }

            for (int j = 0; j < cells; j++)
            {
                for (int i = 0; i < cells; i++)
                {
                    int k00 = j * side + i, k10 = k00 + 1, k01 = k00 + side, k11 = k01 + 1;
                    if (!wet[k00] && !wet[k10] && !wet[k01] && !wet[k11]) continue;
                    Triangle(k00, k01, k11);
                    Triangle(k00, k11, k10);
                }
            }

            int n = vertices.Count;
            var uv = new Vector2[n];
            var normals = new Vector3[n];
            var tangents = new Vector4[n];
            var colors = new Color[n];
            float span = half * 2f;
            for (int k = 0; k < remap.Length; k++)
            {
                int v = remap[k];
                if (v < 0) continue;
                uv[v] = new Vector2((corner[k].x - origin.x) / span, (corner[k].y - origin.y) / span);
                normals[v] = Vector3.up;
                tangents[v] = Tangent;
                colors[v] = new Color(1f, 1f, 1f, inside[k]);
            }

            var mesh = new Mesh { name = name };
            if (n > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uv);
            mesh.normals = normals;
            mesh.tangents = tangents;
            mesh.colors = colors;
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
