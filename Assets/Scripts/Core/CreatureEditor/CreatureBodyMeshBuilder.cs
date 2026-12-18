using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Lofts a <see cref="BodySpine"/> into a closed, watertight body tube (elliptical rings along the spine, a pointed
    /// cap at the tail and the head) and flat-shades it with <see cref="LowPolyMesh.Facet"/> for the style B look.
    /// Ring vertices come from <see cref="EvaluateSurface"/>, so parts placed with it sit exactly on the faceted body
    /// and stay flush however the pegs are moved or resized. Output depends only on its inputs.
    /// </summary>
    public static class CreatureBodyMeshBuilder
    {
        public const int DefaultRings = 18;
        public const int DefaultSides = 10;
        public const int MinRings = 4;
        public const int MaxRings = 64;
        public const int MinSides = 3;
        public const int MaxSides = 48;
        /// <summary>How far each end cap's tip pokes past the last ring, as a fraction of that ring's smaller radius.</summary>
        public const float CapPoint = 0.6f;

        /// <summary>
        /// Builds the faceted body mesh: <paramref name="rings"/> cross-sections from tail to head, each with
        /// <paramref name="sides"/> corners, plus the two end caps. UV u runs round the body, v from tail (0) to head (1).
        /// <paramref name="normalTilt"/> and <paramref name="seed"/> pass through to <see cref="LowPolyMesh.Facet"/>.
        /// </summary>
        public static Mesh Build(BodySpine spine, int rings = DefaultRings, int sides = DefaultSides, float normalTilt = 0f, int seed = 0)
        {
            if (spine == null) throw new ArgumentNullException(nameof(spine));
            if (!spine.IsValid) throw new ArgumentException($"A body spine needs at least {BodySpine.MinPegs} pegs.", nameof(spine));
            rings = Mathf.Clamp(rings, MinRings, MaxRings);
            sides = Mathf.Clamp(sides, MinSides, MaxSides);
            int columns = sides + 1;

            var vertices = new List<Vector3>(rings * columns + 2);
            var uvs = new List<Vector2>(rings * columns + 2);
            var triangles = new List<int>(((rings - 1) * sides * 2 + sides * 2) * 3);

            // The seam column repeats the first so UVs wrap without a backwards smear; welded by position it is closed.
            for (int r = 0; r < rings; r++)
            {
                float t = (float)r / (rings - 1);
                BodySpineSample s = spine.Sample(t);
                for (int c = 0; c < columns; c++)
                {
                    float angle = 360f * (c % sides) / sides;
                    vertices.Add(SurfacePoint(s, angle * Mathf.Deg2Rad));
                    uvs.Add(new Vector2((float)c / sides, t));
                }
            }

            for (int r = 0; r < rings - 1; r++)
            {
                for (int c = 0; c < sides; c++)
                {
                    int a = r * columns + c, b = a + 1, d = a + columns, e = d + 1;
                    // Columns advance from the back toward the right and rings toward the head: (a, d, b) faces outward.
                    triangles.Add(a); triangles.Add(d); triangles.Add(b);
                    triangles.Add(b); triangles.Add(d); triangles.Add(e);
                }
            }

            BodySpineSample tail = spine.Sample(0f);
            int tailTip = vertices.Count;
            vertices.Add(tail.Center - tail.Tangent * (Mathf.Min(tail.RadiusX, tail.RadiusY) * CapPoint));
            uvs.Add(new Vector2(0.5f, 0f));
            BodySpineSample head = spine.Sample(1f);
            int headTip = vertices.Count;
            vertices.Add(head.Center + head.Tangent * (Mathf.Min(head.RadiusX, head.RadiusY) * CapPoint));
            uvs.Add(new Vector2(0.5f, 1f));
            int lastRing = (rings - 1) * columns;
            for (int c = 0; c < sides; c++)
            {
                triangles.Add(tailTip); triangles.Add(c); triangles.Add(c + 1);
                triangles.Add(headTip); triangles.Add(lastRing + c + 1); triangles.Add(lastRing + c);
            }

            var mesh = new Mesh { name = "CreatureBody" };
            mesh.SetVertices(vertices);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            return LowPolyMesh.Facet(mesh, normalTilt, seed, true);
        }

        /// <summary>
        /// The point on the smooth body surface at <paramref name="spineT"/> (0 tail tip, 1 head tip) and
        /// <paramref name="angleDeg"/> round the cross-section (0 top, 90 right, 180 underneath, 270 left), with the
        /// outward normal of the elliptical cross-section there. Matches the mesh's ring vertices exactly.
        /// </summary>
        public static BodySurfacePoint EvaluateSurface(BodySpine spine, float spineT, float angleDeg)
        {
            if (spine == null) throw new ArgumentNullException(nameof(spine));
            BodySpineSample s = spine.Sample(spineT);
            float a = (float.IsNaN(angleDeg) || float.IsInfinity(angleDeg) ? 0f : angleDeg) * Mathf.Deg2Rad;
            float cos = Mathf.Cos(a), sin = Mathf.Sin(a);
            Vector3 normal = (s.Up * (cos / s.RadiusY) + s.Right * (sin / s.RadiusX)).normalized;
            return new BodySurfacePoint(SurfacePoint(s, a), normal, s.Tangent);
        }

        /// <summary>
        /// Where a placed part goes on the body, in body space: on the surface, pushed out along the normal by its
        /// surface offset, oriented with up along the normal and forward toward the head, then turned by its local Euler.
        /// </summary>
        public static Pose PartPose(BodySpine spine, in PartPlacement placement)
        {
            BodySurfacePoint surface = EvaluateSurface(spine, placement.SpineT, placement.AngleDeg);
            Vector3 forward = Vector3.ProjectOnPlane(surface.Tangent, surface.Normal);
            if (forward.sqrMagnitude < 1e-8f) forward = Vector3.Cross(surface.Normal, Vector3.right);
            Quaternion frame = Quaternion.LookRotation(forward.normalized, surface.Normal);
            Vector3 position = surface.Position + surface.Normal * placement.SurfaceOffset;
            return new Pose(position, frame * Quaternion.Euler(placement.LocalEuler));
        }

        private static Vector3 SurfacePoint(in BodySpineSample s, float angleRad)
        {
            return s.Center + s.Up * (Mathf.Cos(angleRad) * s.RadiusY) + s.Right * (Mathf.Sin(angleRad) * s.RadiusX);
        }
    }
}
