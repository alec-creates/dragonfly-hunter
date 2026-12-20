using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Measures a played bug's body length: head to abdomen tip along its own forward axis, from the meshes under it.
    /// Body meshes are found by name (<see cref="IsBodyPart"/>: the species models' Head, Thorax and Abdomen, the moth's
    /// and a worn blueprint's Body), so wings, legs and antennae do not stretch it; with none of those it falls back to
    /// every mesh. Not cheap (walks the hierarchy): measure on a change, never per frame.
    /// </summary>
    public static class CreatureMeasure
    {
        /// <summary>The name of the root a worn Creature Editor blueprint builds under the bug's Model.</summary>
        public const string BlueprintRootName = "Blueprint";

        /// <summary>Whether a mesh named <paramref name="name"/> is part of the body proper.</summary>
        public static bool IsBodyPart(string name) => name == "Head" || name == "Thorax" || name == "Abdomen" || name == "Body";

        /// <summary>
        /// The body length of the bug at <paramref name="root"/>, in metres in world scale, or 0 when it has no meshes yet.
        /// <paramref name="buffer"/> is reused (cleared) for the mesh search.
        /// </summary>
        public static float BodyLength(Transform root, CreatureMeasureMode mode, List<MeshFilter> buffer)
        {
            if (root == null) return 0f;
            buffer ??= new List<MeshFilter>();
            root.GetComponentsInChildren(false, buffer);
            float core = Extent(root, mode, buffer, true);
            float length = core > 0f ? core : Extent(root, mode, buffer, false);
            buffer.Clear();
            return length;
        }

        private static float Extent(Transform root, CreatureMeasureMode mode, List<MeshFilter> filters, bool bodyOnly)
        {
            float min = float.MaxValue, max = float.MinValue;
            Vector3 scale = root.lossyScale;
            float forwardScale = Mathf.Abs(scale.z) > 1e-6f ? Mathf.Abs(scale.z) : 1f;
            for (int f = 0; f < filters.Count; f++)
            {
                MeshFilter filter = filters[f];
                if (filter == null || filter.sharedMesh == null || !Counts(root, filter, mode)) continue;
                if (bodyOnly && !IsBodyPart(filter.name) && !IsBodyPart(filter.transform.parent != null ? filter.transform.parent.name : "")) continue;
                Bounds b = filter.sharedMesh.bounds;
                Transform t = filter.transform;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                    float z = root.InverseTransformPoint(t.TransformPoint(corner)).z;
                    if (z < min) min = z;
                    if (z > max) max = z;
                }
            }
            // InverseTransformPoint divides by the root's own scale: put it back so the length is in world metres.
            return max > min ? (max - min) * forwardScale : 0f;
        }

        private static bool Counts(Transform root, MeshFilter filter, CreatureMeasureMode mode)
        {
            if (!filter.TryGetComponent(out Renderer renderer) || renderer is ParticleSystemRenderer) return false;
            if (mode == CreatureMeasureMode.Visible) return !renderer.forceRenderingOff;
            for (Transform t = filter.transform; t != null && t != root; t = t.parent)
                if (t.name == BlueprintRootName) return false;
            return true;
        }
    }
}
