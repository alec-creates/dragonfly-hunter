using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Dresses a bug's "Model" in its style B meshes from <see cref="CreatureMeshSet"/>: swaps the mesh of each named
    /// piece (keeping its transform, material and collider-free renderer), adds missing pieces such as the dragonfly's
    /// legs, and fits model-space meshes to their piece. Fitted meshes are made once per piece shape and shared.
    /// With no mesh set, or none for the kind, the body keeps its primitives. Where the set also has the legs and abdomen
    /// cut at their joints, those take the place of the whole ones, which stay on the body unseen.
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
        /// <param name="jointed">Swap in walking legs with knees where there are any. Not for a body with its own walk, such as the nymph's.</param>
        public static int Apply(Transform model, CreatureKind kind, bool jointed = true) => Apply(model, kind, Set, jointed);

        /// <summary>As above, from a mesh set of the caller's.</summary>
        public static int Apply(Transform model, CreatureKind kind, CreatureMeshSet meshes, bool jointed = true)
        {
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
            if (jointed && meshes.HasSplitLegs(kind)) changed += SplitLegs(model, kind, meshes);
            return changed;
        }

        // Each piece is a direct child of the model with its origin on its upper joint. The old leg pieces are stretched
        // primitives, so anything turning under one would shear.
        private static int SplitLegs(Transform model, CreatureKind kind, CreatureMeshSet meshes)
        {
            for (int i = 0; i < CreatureJoints.LegCount; i++)
            {
                string leg = CreatureJoints.LegName(i);
                Transform whole = model.Find(leg);
                if (whole == null) whole = model.Find(CreatureJoints.AllLegs);
                // An NPC mantis has no legs to replace: they come in the body's own material.
                Transform look = whole != null ? whole : model.Find("Thorax");
                LegJoints joints = CreatureJoints.Leg(kind, i);
                AddLegPiece(model, leg + CreatureJoints.UpperSuffix, joints.Hip, kind, meshes, look);
                AddLegPiece(model, leg + CreatureJoints.LowerSuffix, joints.Knee, kind, meshes, look);
                // Off as an object, so showing the bug again leaves it off.
                if (whole != null) whole.gameObject.SetActive(false);
            }
            return CreatureJoints.LegCount * 2;
        }

        private static void AddLegPiece(Transform model, string pieceName, Vector3 joint, CreatureKind kind, CreatureMeshSet meshes, Transform look)
        {
            Transform piece = model.Find(pieceName);
            if (piece == null)
            {
                piece = NewPiece(model, pieceName);
                piece.localPosition = joint;
            }
            piece.GetComponent<MeshFilter>().sharedMesh = Fit(meshes.SplitMesh(kind, pieceName), model, piece);
            CopyLook(look, piece);
        }

        /// <summary>
        /// Puts the abdomen's separate pieces over <paramref name="whole"/>, as its siblings, for <see cref="AbdomenChain"/>
        /// to bend. False when there are none. The whole one is only kept from drawing: it is what measures the body
        /// (<see cref="CreatureMeasure"/>), which must not change with how the tail happens to hang.
        /// </summary>
        public static bool SplitAbdomen(Transform whole, CreatureKind kind)
        {
            CreatureMeshSet meshes = Set;
            if (whole == null || meshes == null || !meshes.HasSplitAbdomen(kind)) return false;
            int count = CreatureJoints.Abdomen(kind).Count + 1;
            for (int i = 1; i <= count; i++)
            {
                Transform piece = NewPiece(whole.parent, CreatureJoints.AbdomenPrefix + i);
                piece.gameObject.layer = whole.gameObject.layer;
                piece.SetLocalPositionAndRotation(whole.localPosition, whole.localRotation);
                piece.localScale = whole.localScale;
                piece.GetComponent<MeshFilter>().sharedMesh = meshes.SplitMesh(kind, piece.name);
                CopyLook(whole, piece);
            }
            if (whole.TryGetComponent(out Renderer drawn)) drawn.forceRenderingOff = true;
            return true;
        }

        private static Transform NewPiece(Transform parent, string pieceName)
        {
            var go = new GameObject(pieceName);
            go.layer = parent.gameObject.layer;
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>();
            go.AddComponent<MeshRenderer>();
            return go.transform;
        }

        private static void CopyLook(Transform from, Transform to)
        {
            if (from == null || !from.TryGetComponent(out Renderer source) || !to.TryGetComponent(out Renderer target)) return;
            target.sharedMaterial = source.sharedMaterial;
            target.shadowCastingMode = source.shadowCastingMode;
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
            Transform piece = NewPiece(model, part.path);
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
                piece.GetComponent<Renderer>().sharedMaterial = copy;
            }
            return piece;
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
