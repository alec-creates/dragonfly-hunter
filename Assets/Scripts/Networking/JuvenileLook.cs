using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// The renderers of one juvenile body and the tint it wears (<see cref="JuvenileTint"/>): the lineage's Adult
    /// Blueprint colours on the local larva, and the same on the copy other players see. Tinting swaps in coloured copies
    /// of the body's materials (hit flashes clear property blocks, so a block would not stay), and clearing puts the
    /// originals back. Also copies a body's meshes for the network copy of another player's juvenile. Plain C#.
    /// </summary>
    public sealed class JuvenileLook
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        private readonly List<Renderer> renderers = new List<Renderer>();
        private readonly List<Material[]> originals = new List<Material[]>();
        private readonly List<bool> accent = new List<bool>();
        private readonly List<Material> made = new List<Material>();
        private ulong applied = JuvenileTint.None;

        /// <summary>Takes the mesh renderers among <paramref name="source"/>, remembering their materials as the untinted look.</summary>
        public JuvenileLook(IReadOnlyList<Renderer> source)
        {
            var keys = new List<int>();
            for (int i = 0; i < source.Count; i++)
            {
                Renderer r = source[i];
                if (r == null || !(r is MeshRenderer || r is SkinnedMeshRenderer)) continue;
                renderers.Add(r);
                originals.Add(r.sharedMaterials);
                keys.Add(r.sharedMaterial != null ? r.sharedMaterial.GetHashCode() : 0);
            }
            JuvenileTint.Roles(keys, accent);
        }

        /// <summary>Every mesh renderer under <paramref name="root"/>, switched on or not.</summary>
        public static JuvenileLook Of(GameObject root) =>
            new JuvenileLook(root != null ? root.GetComponentsInChildren<Renderer>(true) : System.Array.Empty<Renderer>());

        public IReadOnlyList<Renderer> Renderers => renderers;

        public ulong Applied => applied;

        /// <summary>Wears <paramref name="tint"/>, or the original colours for <see cref="JuvenileTint.None"/>. Repeats are free.</summary>
        public void Apply(ulong tint)
        {
            if (tint == applied) return;
            Restore();
            applied = tint;
            if (!JuvenileTint.TryUnpack(tint, out Color32 baseColor, out Color32 accentColor)) return;
            for (int i = 0; i < renderers.Count; i++)
            {
                if (renderers[i] == null) continue;
                Material[] source = originals[i];
                var tinted = new Material[source.Length];
                Color color = accent[i] ? accentColor : baseColor;
                for (int m = 0; m < source.Length; m++)
                {
                    if (source[m] == null) continue;
                    var copy = new Material(source[m]) { name = source[m].name + " (lineage)" };
                    if (copy.HasProperty(BaseColorId)) copy.SetColor(BaseColorId, WithAlpha(color, source[m].GetColor(BaseColorId).a));
                    if (copy.HasProperty(ColorId)) copy.SetColor(ColorId, WithAlpha(color, source[m].GetColor(ColorId).a));
                    tinted[m] = copy;
                    made.Add(copy);
                }
                renderers[i].sharedMaterials = tinted;
            }
        }

        /// <summary>The untinted materials of <paramref name="renderer"/>: its originals when this look holds it, else what it wears.</summary>
        public Material[] OriginalMaterials(Renderer renderer)
        {
            int i = renderers.IndexOf(renderer);
            return i >= 0 ? originals[i] : renderer.sharedMaterials;
        }

        /// <summary>Puts the original materials back and frees the tinted copies.</summary>
        public void Restore()
        {
            for (int i = 0; i < renderers.Count; i++)
                if (renderers[i] != null) renderers[i].sharedMaterials = originals[i];
            for (int i = 0; i < made.Count; i++)
                if (made[i] != null) Object.Destroy(made[i]);
            made.Clear();
            applied = JuvenileTint.None;
        }

        /// <summary>
        /// Copies the meshes of <paramref name="source"/> (a local juvenile body, on or off) under <paramref name="parent"/>,
        /// posed as they sit on the source's root, and adds the new renderers to <paramref name="into"/>. Only meshes and
        /// their untinted materials come along (<paramref name="sourceLook"/> knows them when the source is this player's
        /// own tinted juvenile): no colliders or gameplay. Returns the copy's root, or null with no source.
        /// </summary>
        public static Transform CopyMeshes(GameObject source, Transform parent, List<Renderer> into, JuvenileLook sourceLook = null)
        {
            if (source == null) return null;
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
                copy.sharedMaterials = sourceLook != null ? sourceLook.OriginalMaterials(renderer) : renderer.sharedMaterials;
                copy.shadowCastingMode = renderer.shadowCastingMode;
                into.Add(copy);
            }
            return root;
        }

        private static Color WithAlpha(Color c, float a)
        {
            c.a = a;
            return c;
        }
    }
}
