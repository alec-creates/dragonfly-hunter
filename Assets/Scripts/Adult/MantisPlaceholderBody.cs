using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Builds the placeholder mantis from Unity primitives at start-up, from <see cref="MantisPlaceholderShape"/>, so the
    /// mantis is playable before it has a real model. It builds nothing when the body already has a "Model" child, so
    /// dropping a real model in (named Model, with Head, Thorax, Abdomen and WingPivotL/R for the sockets) replaces it.
    /// The primitives carry no colliders: the body's own collider is the only one. Runs before the network glue so the
    /// species look finds its sockets. With <c>nymph</c> set it builds the wingless mantis nymph instead
    /// (<see cref="MantisPlaceholderShape.NymphParts"/>).
    /// </summary>
    [DefaultExecutionOrder(-50)]
    public class MantisPlaceholderBody : MonoBehaviour
    {
        private static readonly Color BodyGreen = new Color(0.45f, 0.70f, 0.25f);
        private static readonly Color WingGreen = new Color(0.62f, 0.80f, 0.45f);

        [Tooltip("Optional. Without one, a plain lit material is made in leaf green.")]
        [SerializeField] private Material bodyMaterial;
        [Tooltip("Optional. Without one, a plain lit material is made in pale green.")]
        [SerializeField] private Material wingMaterial;
        [Tooltip("Build the wingless nymph instead of the adult.")]
        [SerializeField] private bool nymph;

        private void Awake()
        {
            if (transform.Find(MantisPlaceholderShape.ModelName) != null) return;
            Build(transform, bodyMaterial != null ? bodyMaterial : MakeMaterial(BodyGreen),
                wingMaterial != null ? wingMaterial : MakeMaterial(WingGreen), nymph);
        }

        /// <summary>Builds the nymph model under <paramref name="root"/> in the default greens, for a body made at run time.</summary>
        public static Transform BuildNymph(Transform root)
        {
            Material body = MakeMaterial(BodyGreen);
            return Build(root, body, body, true); // the nymph has no wings
        }

        /// <summary>Builds the model under <paramref name="root"/> and returns it.</summary>
        public static Transform Build(Transform root, Material body, Material wing, bool nymph = false)
        {
            var model = new GameObject(MantisPlaceholderShape.ModelName).transform;
            model.SetParent(root, false);
            model.localPosition = new Vector3(0f, nymph ? MantisPlaceholderShape.NymphModelHeight : MantisPlaceholderShape.ModelHeight, 0f);
            model.localRotation = Quaternion.Euler(-(nymph ? MantisPlaceholderShape.NymphStancePitch : MantisPlaceholderShape.StancePitch), 0f, 0f);
            model.localScale = Vector3.one * (nymph ? MantisPlaceholderShape.NymphSize : MantisPlaceholderShape.Size);

            IReadOnlyList<MantisShapePart> parts = nymph ? MantisPlaceholderShape.NymphParts : MantisPlaceholderShape.Parts;
            var built = new Dictionary<string, Transform>(parts.Count);
            for (int i = 0; i < parts.Count; i++)
            {
                MantisShapePart part = parts[i];
                Transform parent = part.Parent != null && built.TryGetValue(part.Parent, out Transform found) ? found : model;
                GameObject go = Make(part.Kind, part.Role == MantisShapeRole.Wing ? wing : body);
                go.name = part.Name;
                Transform t = go.transform;
                t.SetParent(parent, false);
                t.localPosition = part.LocalPosition;
                t.localRotation = Quaternion.Euler(part.LocalEuler);
                t.localScale = part.LocalScale;
                built[part.Name] = t;
            }
            // Style B: the modelled mantis pieces over the primitives (the nymph wears the same, smaller and curled).
            CreatureSkin.Apply(model, CreatureKind.Mantis, !nymph);
            return model;
        }

        private static GameObject Make(MantisShapeKind kind, Material material)
        {
            if (kind == MantisShapeKind.Pivot) return new GameObject();
            PrimitiveType type = kind == MantisShapeKind.Capsule ? PrimitiveType.Capsule
                : kind == MantisShapeKind.Sphere ? PrimitiveType.Sphere
                : PrimitiveType.Cube;
            GameObject go = GameObject.CreatePrimitive(type);
            Collider collider = go.GetComponent<Collider>();
            if (collider != null)
            {
                // Off at once: Destroy waits for the end of the frame, and the ground probe and physics run before that.
                collider.enabled = false;
                Destroy(collider);
            }
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go;
        }

        private static Material MakeMaterial(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            return new Material(shader) { color = color, hideFlags = HideFlags.DontSave };
        }
    }
}
