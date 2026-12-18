using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// Draws the creature being edited: the faceted body lofted live by <see cref="CreatureBodyMeshBuilder"/> (base colour
    /// on the back and sides, accent on the belly via <see cref="CreatureBodyPaint"/>), every placed part flush on the
    /// surface through <see cref="CreatureBodyMeshBuilder.PartPose"/>, and the clickable skeleton peg handles that ride
    /// just above the body along the spine. Its transform is body space. It only reads the
    /// <see cref="CreatureEditorState"/>; <see cref="CreatureEditorScreen"/> turns input into commands.
    /// </summary>
    public sealed class CreatureEditorRig : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");

        [SerializeField] private Material bodyMaterial;
        [SerializeField] private Material partMaterial;
        [SerializeField] private Material pegMaterial;
        [SerializeField] private Color pegColor = new Color(0.93f, 0.92f, 0.88f);
        [SerializeField] private Color pegSelectedColor = new Color(0.91f, 0.64f, 0.24f);
        [Tooltip("Faceted body resolution: cross-sections from tail to head.")]
        [SerializeField] private int rings = 22;
        [Tooltip("Faceted body resolution: corners round each cross-section.")]
        [SerializeField] private int sides = 10;

        private readonly List<CreaturePartVisual> parts = new List<CreaturePartVisual>();
        private readonly List<PartPlacement> placements = new List<PartPlacement>();
        private readonly List<Transform> pegHandles = new List<Transform>();
        private readonly List<float> pegTs = new List<float>();
        private Transform partRoot;
        private Transform pegRoot;
        private MeshFilter bodyFilter;
        private MeshRenderer bodyRenderer;
        private MeshCollider bodyCollider;
        private Mesh bodyMesh;
        private Material baseMaterial;
        private Material accentMaterial;
        private LineRenderer spineLine;
        private LineRenderer pegRing;
        private MaterialPropertyBlock block;
        private CreatureBlueprint shownBlueprint;
        private int seenRevision = -1;
        private int seenStructure = -1;
        private bool pegsShown = true;

        /// <summary>A size unit for parts and handles from the body's thickest peg (1 for the starter dragonfly's head).</summary>
        public float BodyScale { get; private set; } = 1f;

        /// <summary>How far above the body surface each peg handle floats, in body space.</summary>
        public float HandleLift => 0.05f * BodyScale;

        /// <summary>World-space bounds of the body and parts.</summary>
        public Bounds WorldBounds
        {
            get
            {
                Bounds bounds = bodyRenderer != null ? bodyRenderer.bounds : new Bounds(transform.position, Vector3.one);
                for (int i = 0; i < parts.Count; i++)
                    foreach (Renderer r in parts[i].GetComponentsInChildren<Renderer>())
                        bounds.Encapsulate(r.bounds);
                return bounds;
            }
        }

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            var body = new GameObject("Body");
            body.transform.SetParent(transform, false);
            bodyFilter = body.AddComponent<MeshFilter>();
            bodyRenderer = body.AddComponent<MeshRenderer>();
            bodyCollider = body.AddComponent<MeshCollider>();
            Material source = bodyMaterial != null ? bodyMaterial : partMaterial;
            baseMaterial = new Material(source) { name = "CreatureBodyBase (runtime)" };
            accentMaterial = new Material(source) { name = "CreatureBodyAccent (runtime)" };
            bodyRenderer.sharedMaterials = new[] { baseMaterial, accentMaterial };

            partRoot = new GameObject("Parts").transform;
            partRoot.SetParent(transform, false);
            pegRoot = new GameObject("Pegs").transform;
            pegRoot.SetParent(transform, false);
            spineLine = MakeLine("SpineLine", false);
            pegRing = MakeLine("PegRing", true);
        }

        private void OnDestroy()
        {
            if (bodyMesh != null) Destroy(bodyMesh);
            if (baseMaterial != null) Destroy(baseMaterial);
            if (accentMaterial != null) Destroy(accentMaterial);
        }

        /// <summary>Brings the drawing up to date with <paramref name="state"/>; cheap when nothing changed.</summary>
        public void Sync(CreatureEditorState state, bool showPegs)
        {
            CreatureBlueprint blueprint = state.Blueprint;
            bool newCreature = blueprint != shownBlueprint;
            if (newCreature)
            {
                shownBlueprint = blueprint;
                BodyScale = MeasureScale(blueprint.Spine);
                seenStructure = -1;
            }
            if (state.StructureRevision != seenStructure)
            {
                seenStructure = state.StructureRevision;
                RebuildParts(blueprint);
                seenRevision = -1;
            }
            if (state.Revision != seenRevision || showPegs != pegsShown)
            {
                seenRevision = state.Revision;
                pegsShown = showPegs;
                RebuildBody(blueprint);
                PoseParts(blueprint);
                UpdatePegs(state, showPegs);
            }

            float pulse = 0.35f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f);
            for (int i = 0; i < parts.Count; i++)
            {
                bool selected = state.Selection == CreatureEditorSelection.Part && parts[i].SourceIndex == state.SelectedIndex;
                parts[i].Highlight(selected ? pulse : 0f);
            }
        }

        // ---------- Picking (rays in world space) ----------

        /// <summary>Where <paramref name="ray"/> first hits the body, in body space.</summary>
        public bool RaycastBody(Ray ray, out Vector3 bodyPoint, out float distance)
        {
            bodyPoint = default;
            distance = float.PositiveInfinity;
            if (bodyCollider == null || bodyCollider.sharedMesh == null) return false;
            if (!bodyCollider.Raycast(ray, out RaycastHit hit, 1000f)) return false;
            bodyPoint = transform.InverseTransformPoint(hit.point);
            distance = hit.distance;
            return true;
        }

        /// <summary>The nearest placed part under <paramref name="ray"/>.</summary>
        public bool RaycastPart(Ray ray, out int sourceIndex, out bool mirrorCopy, out float distance)
        {
            sourceIndex = -1;
            mirrorCopy = false;
            distance = float.PositiveInfinity;
            for (int i = 0; i < parts.Count; i++)
            {
                if (!parts[i].Raycast(ray, out float d) || d >= distance) continue;
                distance = d;
                sourceIndex = parts[i].SourceIndex;
                mirrorCopy = parts[i].IsMirrorCopy;
            }
            return sourceIndex >= 0;
        }

        /// <summary>The nearest visible peg handle under <paramref name="ray"/>.</summary>
        public bool RaycastPeg(Ray ray, out int index, out float distance)
        {
            index = -1;
            distance = float.PositiveInfinity;
            if (!pegsShown) return false;
            for (int i = 0; i < pegHandles.Count; i++)
            {
                if (!pegHandles[i].gameObject.activeSelf) continue;
                if (!pegHandles[i].TryGetComponent(out Collider c) || !c.Raycast(ray, out RaycastHit hit, 1000f)) continue;
                if (hit.distance >= distance) continue;
                distance = hit.distance;
                index = i;
            }
            return index >= 0;
        }

        /// <summary>The world position of peg <paramref name="index"/>'s handle.</summary>
        public Vector3 HandleWorld(int index) => index >= 0 && index < pegHandles.Count ? pegHandles[index].position : transform.position;

        /// <summary>Body-space offset from peg <paramref name="index"/>'s centre to its handle.</summary>
        public Vector3 HandleOffset(BodySpine spine, int index)
        {
            if (index < 0 || index >= spine.PegCount) return Vector3.zero;
            BodySpineSample s = spine.Sample(PegT(spine, index));
            return s.Up * (spine.GetPeg(index).RadiusY + HandleLift);
        }

        // ---------- Building ----------

        private void RebuildBody(CreatureBlueprint blueprint)
        {
            Mesh mesh = CreatureBodyMeshBuilder.Build(blueprint.Spine, rings, sides);
            CreatureBodyPaint.SplitAccent(mesh);
            bodyFilter.sharedMesh = mesh;
            bodyCollider.sharedMesh = null;
            bodyCollider.sharedMesh = mesh;
            if (bodyMesh != null) Destroy(bodyMesh);
            bodyMesh = mesh;
            SetColor(baseMaterial, blueprint.BodyBaseColor);
            SetColor(accentMaterial, blueprint.BodyAccentColor);
        }

        private void RebuildParts(CreatureBlueprint blueprint)
        {
            for (int i = 0; i < parts.Count; i++)
                if (parts[i] != null) Destroy(parts[i].gameObject);
            parts.Clear();
            blueprint.ExpandPlacements(placements);
            for (int i = 0; i < placements.Count; i++)
                parts.Add(CreaturePartVisual.Create(partRoot, placements[i], partMaterial, BodyScale));
        }

        private void PoseParts(CreatureBlueprint blueprint)
        {
            blueprint.ExpandPlacements(placements);
            int count = Mathf.Min(placements.Count, parts.Count);
            for (int i = 0; i < count; i++)
                parts[i].Place(CreatureBodyMeshBuilder.PartPose(blueprint.Spine, placements[i]), placements[i].Scale);
        }

        private void UpdatePegs(CreatureEditorState state, bool show)
        {
            BodySpine spine = state.Blueprint.Spine;
            while (pegHandles.Count < spine.PegCount) pegHandles.Add(MakeHandle(pegHandles.Count));
            float size = Mathf.Max(0.022f, 0.05f * BodyScale);
            var points = new Vector3[spine.PegCount];
            for (int i = 0; i < pegHandles.Count; i++)
            {
                bool active = show && i < spine.PegCount;
                pegHandles[i].gameObject.SetActive(active);
                if (!active) continue;
                Vector3 local = spine.GetPeg(i).Position + HandleOffset(spine, i);
                pegHandles[i].localPosition = local;
                bool selected = state.Selection == CreatureEditorSelection.Peg && state.SelectedIndex == i;
                pegHandles[i].localScale = Vector3.one * size * (selected ? 1.35f : 1f);
                points[i] = local;
                Renderer r = pegHandles[i].GetComponent<Renderer>();
                r.GetPropertyBlock(block);
                Color c = selected ? pegSelectedColor : pegColor;
                block.SetColor(BaseColorId, c);
                block.SetColor(ColorId, c);
                r.SetPropertyBlock(block);
            }

            spineLine.enabled = show;
            if (show)
            {
                spineLine.widthMultiplier = size * 0.18f;
                spineLine.positionCount = points.Length;
                spineLine.SetPositions(points);
            }

            // The selected peg's cross-section, so width and height read at a glance.
            bool ring = show && state.Selection == CreatureEditorSelection.Peg;
            pegRing.enabled = ring;
            if (ring)
            {
                BodySpineSample s = spine.Sample(PegT(spine, state.SelectedIndex));
                const int corners = 32;
                pegRing.positionCount = corners;
                pegRing.widthMultiplier = size * 0.14f;
                for (int k = 0; k < corners; k++)
                {
                    float a = k * Mathf.PI * 2f / corners;
                    pegRing.SetPosition(k, s.Center + s.Up * (Mathf.Cos(a) * s.RadiusY * 1.12f) + s.Right * (Mathf.Sin(a) * s.RadiusX * 1.12f));
                }
            }
        }

        // Pegs sit at the spine's length fractions: Sample passes through each peg there.
        private static float PegT(BodySpine spine, int index)
        {
            float total = spine.Length;
            if (total < 1e-6f) return 0f;
            float walked = 0f;
            for (int i = 1; i <= index; i++) walked += Vector3.Distance(spine.GetPeg(i - 1).Position, spine.GetPeg(i).Position);
            return Mathf.Clamp01(walked / total);
        }

        private static float MeasureScale(BodySpine spine)
        {
            float thickest = 0f;
            for (int i = 0; i < spine.PegCount; i++)
            {
                BodyPeg p = spine.GetPeg(i);
                thickest = Mathf.Max(thickest, Mathf.Max(p.RadiusX, p.RadiusY));
            }
            return Mathf.Clamp(thickest / 0.15f, 0.35f, 2.5f);
        }

        private Transform MakeHandle(int index)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Peg " + index;
            go.GetComponent<MeshFilter>().sharedMesh = LowPolyMesh.Primitive(PrimitiveType.Sphere);
            go.transform.SetParent(pegRoot, false);
            Renderer r = go.GetComponent<Renderer>();
            r.sharedMaterial = pegMaterial != null ? pegMaterial : partMaterial;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        private LineRenderer MakeLine(string name, bool loop)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var line = go.AddComponent<LineRenderer>();
            line.useWorldSpace = false;
            line.loop = loop;
            line.sharedMaterial = pegMaterial != null ? pegMaterial : partMaterial;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.numCapVertices = 2;
            line.startColor = line.endColor = pegColor;
            line.enabled = false;
            return line;
        }

        private static void SetColor(Material material, Color32 color)
        {
            if (material.HasProperty(BaseColorId)) material.SetColor(BaseColorId, color);
            if (material.HasProperty(ColorId)) material.SetColor(ColorId, color);
        }
    }
}
