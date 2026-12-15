using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Collects many small pieces (reed blades, pads, rocks) into one mesh in world space, so a whole field of them
    /// draws in a handful of calls. UV0 follows the <c>WindFoliage</c> contract: x is a per-piece random phase,
    /// y runs 0 at a blade's base to 1 at its tip.
    /// </summary>
    internal sealed class MeshBatch
    {
        private readonly List<Vector3> vertices = new List<Vector3>();
        private readonly List<Vector3> normals = new List<Vector3>();
        private readonly List<Vector2> uvs = new List<Vector2>();
        private readonly List<int> triangles = new List<int>();

        public int VertexCount => vertices.Count;

        /// <summary>
        /// A tapered prism standing on its local origin along local Y, flat shaded. Its base is open (it stands in the
        /// ground) unless <paramref name="capBase"/>; its tip is closed when it has width.
        /// </summary>
        public void AddPrism(Matrix4x4 m, int sides, float baseRadius, float tipRadius, float height, float phase,
                             float uvBase = 0f, float uvTip = 1f, bool capBase = false, float startAngle = 0f)
        {
            float step = Mathf.PI * 2f / sides;
            for (int s = 0; s < sides; s++)
            {
                float a0 = startAngle + s * step;
                float a1 = a0 + step;
                Vector3 b0 = new Vector3(Mathf.Cos(a0) * baseRadius, 0f, Mathf.Sin(a0) * baseRadius);
                Vector3 b1 = new Vector3(Mathf.Cos(a1) * baseRadius, 0f, Mathf.Sin(a1) * baseRadius);
                Vector3 t0 = new Vector3(Mathf.Cos(a0) * tipRadius, height, Mathf.Sin(a0) * tipRadius);
                Vector3 t1 = new Vector3(Mathf.Cos(a1) * tipRadius, height, Mathf.Sin(a1) * tipRadius);
                float mid = a0 + step * 0.5f;
                Vector3 outward = new Vector3(Mathf.Cos(mid), 0f, Mathf.Sin(mid));
                AddQuad(m, b0, b1, t1, t0, outward, new Vector2(phase, uvBase), new Vector2(phase, uvTip));
            }
            if (tipRadius > 0.02f) AddCap(m, sides, tipRadius, height, Vector3.up, new Vector2(phase, uvTip), startAngle);
            if (capBase) AddCap(m, sides, baseRadius, 0f, Vector3.down, new Vector2(phase, uvBase), startAngle);
        }

        /// <summary>A flat disc facing up, with an optional notch cut out of it (a lily pad).</summary>
        public void AddDisc(Matrix4x4 m, float radius, int segments, float notchDegrees, float phase)
        {
            int centre = vertices.Count;
            vertices.Add(m.MultiplyPoint3x4(Vector3.zero));
            normals.Add(m.MultiplyVector(Vector3.up).normalized);
            uvs.Add(new Vector2(phase, 0f));
            float notch = notchDegrees * Mathf.Deg2Rad;
            float span = Mathf.PI * 2f - notch;
            for (int i = 0; i <= segments; i++)
            {
                float a = notch * 0.5f + span * i / segments;
                vertices.Add(m.MultiplyPoint3x4(new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius)));
                normals.Add(m.MultiplyVector(Vector3.up).normalized);
                uvs.Add(new Vector2(phase, 0f));
            }
            for (int i = 0; i < segments; i++)
            {
                // Clockwise seen from above: Unity's front face.
                triangles.Add(centre);
                triangles.Add(centre + 2 + i);
                triangles.Add(centre + 1 + i);
            }
        }

        /// <summary>Copies another mesh in, transformed. Its UVs are replaced by (phase, uvY).</summary>
        public void AddMesh(Mesh source, Matrix4x4 m, float phase = 0f, float uvY = 0f)
        {
            int start = vertices.Count;
            Vector3[] v = source.vertices;
            Vector3[] n = source.normals;
            Matrix4x4 normalMatrix = m.inverse.transpose;
            for (int i = 0; i < v.Length; i++)
            {
                vertices.Add(m.MultiplyPoint3x4(v[i]));
                normals.Add(normalMatrix.MultiplyVector(n[i]).normalized);
                uvs.Add(new Vector2(phase, uvY));
            }
            int[] t = source.triangles;
            for (int i = 0; i < t.Length; i++) triangles.Add(start + t[i]);
        }

        public Mesh Build(string name)
        {
            var mesh = new Mesh { name = name };
            if (vertices.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private void AddQuad(Matrix4x4 m, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 outward, Vector2 uvLow, Vector2 uvHigh)
        {
            Vector3 wa = m.MultiplyPoint3x4(a), wb = m.MultiplyPoint3x4(b), wc = m.MultiplyPoint3x4(c), wd = m.MultiplyPoint3x4(d);
            Vector3 normal = Vector3.Cross(wb - wa, wd - wa).normalized;
            Vector3 worldOut = m.MultiplyVector(outward);
            bool flip = Vector3.Dot(normal, worldOut) < 0f;
            if (flip) normal = -normal;

            int start = vertices.Count;
            vertices.Add(wa); vertices.Add(wb); vertices.Add(wc); vertices.Add(wd);
            for (int i = 0; i < 4; i++) normals.Add(normal);
            uvs.Add(uvLow); uvs.Add(uvLow); uvs.Add(uvHigh); uvs.Add(uvHigh);
            // Unity's front face is the side cross(p1 - p0, p2 - p0) points to.
            if (Vector3.Dot(Vector3.Cross(wb - wa, wc - wa), normal) > 0f)
            {
                triangles.Add(start); triangles.Add(start + 1); triangles.Add(start + 2);
                triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 3);
            }
            else
            {
                triangles.Add(start); triangles.Add(start + 2); triangles.Add(start + 1);
                triangles.Add(start); triangles.Add(start + 3); triangles.Add(start + 2);
            }
        }

        private void AddCap(Matrix4x4 m, int sides, float radius, float y, Vector3 facing, Vector2 uv, float startAngle)
        {
            Vector3 normal = m.MultiplyVector(facing).normalized;
            int centre = vertices.Count;
            vertices.Add(m.MultiplyPoint3x4(new Vector3(0f, y, 0f)));
            normals.Add(normal);
            uvs.Add(uv);
            float step = Mathf.PI * 2f / sides;
            for (int s = 0; s < sides; s++)
            {
                float a = startAngle + s * step;
                vertices.Add(m.MultiplyPoint3x4(new Vector3(Mathf.Cos(a) * radius, y, Mathf.Sin(a) * radius)));
                normals.Add(normal);
                uvs.Add(uv);
            }
            for (int s = 0; s < sides; s++)
            {
                int a = centre + 1 + s;
                int b = centre + 1 + (s + 1) % sides;
                Vector3 pa = vertices[a] - vertices[centre];
                Vector3 pb = vertices[b] - vertices[centre];
                bool front = Vector3.Dot(Vector3.Cross(pa, pb), normal) > 0f;
                triangles.Add(centre);
                triangles.Add(front ? a : b);
                triangles.Add(front ? b : a);
            }
        }
    }
}
