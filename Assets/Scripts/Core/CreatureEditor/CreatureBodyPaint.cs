using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Splits a faceted body from <see cref="CreatureBodyMeshBuilder.Build"/> into two submeshes so the body base and
    /// accent colours can each have a material: submesh 0 is the back and sides (base colour), submesh 1 the belly band
    /// (accent colour). A face belongs to the belly when its UV u (which runs round the body, 0 on top and 0.5
    /// underneath) falls inside the band.
    /// </summary>
    public static class CreatureBodyPaint
    {
        public const float DefaultBellyFrom = 0.3f;
        public const float DefaultBellyTo = 0.7f;

        /// <summary>
        /// Rewrites <paramref name="mesh"/>'s triangles into the two submeshes and returns how many triangles went to the
        /// accent. Faces whose mean u lies in [<paramref name="bellyFrom"/>, <paramref name="bellyTo"/>] are accent.
        /// </summary>
        public static int SplitAccent(Mesh mesh, float bellyFrom = DefaultBellyFrom, float bellyTo = DefaultBellyTo)
        {
            if (mesh == null) throw new ArgumentNullException(nameof(mesh));
            var uvs = new List<Vector2>();
            mesh.GetUVs(0, uvs);
            var all = new List<int>();
            for (int sub = 0; sub < mesh.subMeshCount; sub++)
            {
                var part = new List<int>();
                mesh.GetTriangles(part, sub);
                all.AddRange(part);
            }

            var body = new List<int>(all.Count);
            var accent = new List<int>(all.Count / 2);
            for (int i = 0; i + 2 < all.Count; i += 3)
            {
                int a = all[i], b = all[i + 1], c = all[i + 2];
                float u = uvs.Count > 0 ? (uvs[a].x + uvs[b].x + uvs[c].x) / 3f : 0f;
                List<int> target = IsBelly(u, bellyFrom, bellyTo) ? accent : body;
                target.Add(a);
                target.Add(b);
                target.Add(c);
            }

            mesh.subMeshCount = 2;
            mesh.SetTriangles(body, 0, false);
            mesh.SetTriangles(accent, 1, false);
            mesh.RecalculateBounds();
            return accent.Count / 3;
        }

        /// <summary>True when a face whose UV u is <paramref name="u"/> lies in the belly band.</summary>
        public static bool IsBelly(float u, float bellyFrom = DefaultBellyFrom, float bellyTo = DefaultBellyTo) => u >= bellyFrom && u <= bellyTo;
    }
}
