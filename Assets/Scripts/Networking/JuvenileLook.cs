using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>Copies a local juvenile body's meshes for the network copy of another player's juvenile.</summary>
    public static class JuvenileLook
    {
        /// <summary>
        /// Copies the meshes of <paramref name="source"/> (a local juvenile body, on or off) under <paramref name="parent"/>,
        /// posed as they rest on the source's root, and adds the new renderers to <paramref name="into"/>. Only meshes and
        /// their materials come along: no colliders or gameplay. Returns the copy's root, or null with no source.
        /// </summary>
        public static Transform CopyMeshes(GameObject source, Transform parent, List<Renderer> into)
        {
            if (source == null) return null;
            // Copied mid-stride, the copy would take that pose for its rest.
            if (source.TryGetComponent(out RigAnimator animator)) animator.Rest();
            var root = new GameObject(source.name + " (look)").transform;
            root.SetParent(parent, false);
            Matrix4x4 toSource = source.transform.worldToLocalMatrix;
            MeshFilter[] filters = source.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter filter = filters[i];
                if (filter.sharedMesh == null || !filter.TryGetComponent(out MeshRenderer renderer)) continue;
                var piece = new GameObject(filter.name);
                piece.transform.SetParent(root, false);
                Matrix4x4 pose = toSource * filter.transform.localToWorldMatrix;
                piece.transform.localPosition = pose.GetPosition();
                piece.transform.localRotation = pose.rotation;
                piece.transform.localScale = pose.lossyScale;
                piece.AddComponent<MeshFilter>().sharedMesh = filter.sharedMesh;
                var copy = piece.AddComponent<MeshRenderer>();
                copy.sharedMaterials = renderer.sharedMaterials;
                copy.shadowCastingMode = renderer.shadowCastingMode;
                into.Add(copy);
            }
            return root;
        }
    }
}
