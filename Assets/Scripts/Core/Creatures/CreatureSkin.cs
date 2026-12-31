using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Dresses a bug's "Model" in its style B meshes from <see cref="CreatureMeshSet"/>: swaps the mesh of each named
    /// piece (keeping its transform, material and collider-free renderer), adds missing pieces such as the dragonfly's
    /// legs, and fits model-space meshes to their piece. Fitted meshes are made once per piece shape and shared.
    /// With no mesh set, or none for the kind, the body keeps its primitives.
    /// </summary>
    public static class CreatureSkin
    {
        private static readonly Dictionary<string, Mesh> fitted = new Dictionary<string, Mesh>();
        private static readonly Dictionary<string, Material> borrowed = new Dictionary<string, Material>();
        private static CreatureMeshSet set;
        private static bool looked;

        /// <summary>The loaded mesh set, or null.</summary>
        public static CreatureMeshSet Set
        {
            get
            {
                if (!looked || set == null)
                {
                    set = CreatureMeshSet.Load();
                    looked = true;
                }
                return set;
            }
        }

        /// <summary>Dresses <paramref name="model"/> as <paramref name="kind"/>. Returns how many pieces changed.</summary>
        public static int Apply(Transform model, CreatureKind kind)
        {
            CreatureMeshSet meshes = Set;
            if (model == null || meshes == null) return 0;
            CreatureMeshSet.Part[] parts = meshes.For(kind);
            int changed = 0;
            var targets = new List<Transform>();
            for (int p = 0; p < parts.Length; p++)
            {
                CreatureMeshSet.Part part = parts[p];
                if (part.mesh == null || string.IsNullOrEmpty(part.path)) continue;
                targets.Clear();
                Find(model, part.path, targets);
                if (targets.Count == 0 && part.addIfMissing) targets.Add(AddPiece(model, part));
                for (int i = 0; i < targets.Count; i++)
                {
                    if (!targets[i].TryGetComponent(out MeshFilter filter)) continue;
                    filter.sharedMesh = part.modelSpace ? Fit(part.mesh, model, targets[i]) : part.mesh;
                    changed++;
                }
            }
            return changed;
        }

        /// <summary>The style B mesh for a piece SpeciesLook adds, or null to keep the primitive's.</summary>
        public static Mesh PieceMesh(CreatureKind kind, string pieceName) => Set != null ? Set.PieceMesh(kind, pieceName) : null;

        private static void Find(Transform model, string paths, List<Transform> found)
        {
            foreach (string path in paths.Split('|'))
            {
                if (path.IndexOf('/') >= 0)
                {
                    Transform t = model.Find(path);
                    if (t != null) found.Add(t);
                    continue;
                }
                for (int i = 0; i < model.childCount; i++)
                    if (model.GetChild(i).name == path) found.Add(model.GetChild(i));
            }
        }

        private static Transform AddPiece(Transform model, CreatureMeshSet.Part part)
        {
            var go = new GameObject(part.path);
            go.layer = model.gameObject.layer;
            go.transform.SetParent(model, false);
            go.AddComponent<MeshFilter>();
            var renderer = go.AddComponent<MeshRenderer>();
            Transform from = string.IsNullOrEmpty(part.materialFrom) ? null : model.Find(part.materialFrom);
            if (from != null && from.TryGetComponent(out Renderer source))
            {
                // A copy, so recolouring the body (SpeciesLook) never repaints the legs.
                string key = source.sharedMaterial != null ? source.sharedMaterial.GetEntityId().ToString() : "none";
                if (!borrowed.TryGetValue(key, out Material copy) || copy == null)
                {
                    copy = source.sharedMaterial != null ? new Material(source.sharedMaterial) { name = part.path } : null;
                    borrowed[key] = copy;
                }
                renderer.sharedMaterial = copy;
            }
            return go.transform;
        }

        // A model-space mesh carried into the piece's own space, so it lands where it was modelled whatever the piece's
        // transform. Shared by every piece with the same transform.
        private static Mesh Fit(Mesh mesh, Transform model, Transform piece)
        {
            Matrix4x4 local = LocalToModel(model, piece).inverse;
            string key = mesh.GetEntityId() + "|" + local.ToString("F4");
            if (fitted.TryGetValue(key, out Mesh made) && made != null) return made;
            Vector3[] vertices = mesh.vertices;
            for (int i = 0; i < vertices.Length; i++) vertices[i] = local.MultiplyPoint3x4(vertices[i]);
            made = Object.Instantiate(mesh);
            made.name = mesh.name;
            made.hideFlags = HideFlags.DontSave;
            made.vertices = vertices;
            made.RecalculateNormals();
            made.RecalculateBounds();
            fitted[key] = made;
            return made;
        }

        // The piece's transform relative to the model, from local transforms only, so a scaled or moving body fits the same.
        private static Matrix4x4 LocalToModel(Transform model, Transform piece)
        {
            Matrix4x4 m = Matrix4x4.identity;
            for (Transform t = piece; t != null && t != model; t = t.parent)
                m = Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale) * m;
            return m;
        }
    }
}
