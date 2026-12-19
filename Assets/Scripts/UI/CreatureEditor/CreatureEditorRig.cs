using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// Draws the creature being edited: the faceted body lofted live by <see cref="CreatureBodyMeshBuilder"/> with its
    /// body pattern painted per facet by <see cref="CreatureBodyPattern"/> (base and accent colours through a tiny
    /// point-filtered palette texture on one lit material), every placed part flush on the surface through
    /// <see cref="CreatureBodyMeshBuilder.PartPose"/>, the clickable skeleton peg handles that ride just above the body
    /// along the spine, a live preview of a part being dragged in from the palette, and the Pitch / Yaw / Roll rotation
    /// rings round the selected part, and the Animate tab's procedural clips (<see cref="CreatureAnimationPose"/>) on top
    /// of the rest pose. Its transform is body space. It only reads the <see cref="CreatureEditorState"/>;
    /// <see cref="CreatureEditorScreen"/> turns input into commands.
    /// </summary>
    public sealed class CreatureEditorRig : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int ZTestId = Shader.PropertyToID("_ZTest");
        private const int RingCorners = 64;

        [SerializeField] private Material bodyMaterial;
        [SerializeField] private Material partMaterial;
        [SerializeField] private Material pegMaterial;
        [SerializeField] private Color pegColor = new Color(0.93f, 0.92f, 0.88f);
        [SerializeField] private Color pegSelectedColor = new Color(0.91f, 0.64f, 0.24f);
        [Tooltip("Faceted body resolution: cross-sections from tail to head.")]
        [SerializeField] private int rings = 30;
        [Tooltip("Faceted body resolution: corners round each cross-section.")]
        [SerializeField] private int sides = 12;
        [SerializeField] private Color pitchRingColor = new Color(0.92f, 0.32f, 0.3f);
        [SerializeField] private Color yawRingColor = new Color(0.42f, 0.84f, 0.36f);
        [SerializeField] private Color rollRingColor = new Color(0.36f, 0.56f, 0.96f);
        [Tooltip("World height of the studio floor that legs reach down to.")]
        [SerializeField] private float groundY = 0f;

        private readonly List<CreaturePartVisual> parts = new List<CreaturePartVisual>();
        private readonly List<PartPlacement> placements = new List<PartPlacement>();
        private readonly List<Transform> pegHandles = new List<Transform>();
        private readonly List<float> pegTs = new List<float>();
        // Per part visual: its front-to-back leg pair rank for the walk gait, or -1 when it is not a leg.
        private readonly List<int> legRanks = new List<int>();
        private readonly List<float> legTs = new List<float>();
        private readonly List<int> legParts = new List<int>();
        private readonly List<int> rankScratch = new List<int>();
        private Transform partRoot;
        private Transform animRoot;
        private readonly List<Pose> restPoses = new List<Pose>();
        private bool animating;
        private Transform pegRoot;
        private MeshFilter bodyFilter;
        private MeshRenderer bodyRenderer;
        private MeshCollider bodyCollider;
        private Mesh bodyMesh;
        private Material bodyPatternMaterial;
        private Texture2D bodyPalette;
        private readonly LineRenderer[] ringLines = new LineRenderer[3];
        private readonly Material[] ringMaterials = new Material[3];
        private readonly Vector3[] ringPoints = new Vector3[RingCorners];
        private readonly Vector3[] ringScratch = new Vector3[RingCorners];
        private readonly List<CreaturePartVisual> previewParts = new List<CreaturePartVisual>();
        private readonly List<PartPlacement> previewPlacements = new List<PartPlacement>();
        private CreatureBlueprint previewScratch;
        private string previewId;
        private bool previewMirrored;
        private bool ringsShown;
        private bool ringOnMirror;
        private int ringHover = -1;
        private int ringActive = -1;
        private Vector3 ringCenter;
        private Quaternion ringRotation = Quaternion.identity;
        private float ringRadius;
        private int ringRadiusKey = int.MinValue;
        private int hoverPeg = -1;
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

        /// <summary>Leg size unit per body scale: the walk stride and leg reach limits are multiples of this.</summary>
        public const float LegSizePerBodyScale = 0.5f;

        /// <summary>World height of the studio floor that every leg reaches down to.</summary>
        public float GroundY => groundY;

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
            // Body and parts hang off one pivot the Animate tab moves; pegs and rings stay in plain body space.
            animRoot = new GameObject("Animated").transform;
            animRoot.SetParent(transform, false);
            var body = new GameObject("Body");
            body.transform.SetParent(animRoot, false);
            bodyFilter = body.AddComponent<MeshFilter>();
            bodyRenderer = body.AddComponent<MeshRenderer>();
            bodyCollider = body.AddComponent<MeshCollider>();
            Material source = bodyMaterial != null ? bodyMaterial : partMaterial;
            bodyPalette = new Texture2D(CreatureBodyPattern.LevelCount, 1, TextureFormat.RGBA32, false)
            {
                name = "CreatureBodyPalette (runtime)",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            bodyPatternMaterial = new Material(source) { name = "CreatureBodyPattern (runtime)" };
            if (bodyPatternMaterial.HasProperty(BaseMapId)) bodyPatternMaterial.SetTexture(BaseMapId, bodyPalette);
            if (bodyPatternMaterial.HasProperty(MainTexId)) bodyPatternMaterial.SetTexture(MainTexId, bodyPalette);
            SetColor(bodyPatternMaterial, Color.white);
            bodyRenderer.sharedMaterial = bodyPatternMaterial;

            partRoot = new GameObject("Parts").transform;
            partRoot.SetParent(animRoot, false);
            pegRoot = new GameObject("Pegs").transform;
            pegRoot.SetParent(transform, false);
            spineLine = MakeLine("SpineLine", false);
            pegRing = MakeLine("PegRing", true);
            Color[] ringColors = { pitchRingColor, yawRingColor, rollRingColor };
            string[] ringNames = { "PitchRing", "YawRing", "RollRing" };
            for (int i = 0; i < 3; i++)
            {
                ringLines[i] = MakeLine(ringNames[i], true);
                ringMaterials[i] = new Material(ringLines[i].sharedMaterial) { name = ringNames[i] + " (runtime)" };
                // Drawn last and, where the shader allows, through the body so the rings never hide behind the part.
                ringMaterials[i].renderQueue = 3100;
                if (ringMaterials[i].HasProperty(ZTestId)) ringMaterials[i].SetFloat(ZTestId, (float)UnityEngine.Rendering.CompareFunction.Always);
                SetColor(ringMaterials[i], ringColors[i]);
                ringLines[i].sharedMaterial = ringMaterials[i];
                ringLines[i].positionCount = RingCorners;
            }
        }

        private void OnDestroy()
        {
            if (bodyMesh != null) Destroy(bodyMesh);
            if (bodyPatternMaterial != null) Destroy(bodyPatternMaterial);
            if (bodyPalette != null) Destroy(bodyPalette);
            for (int i = 0; i < ringMaterials.Length; i++)
                if (ringMaterials[i] != null) Destroy(ringMaterials[i]);
        }

        /// <summary>Brings the drawing up to date with <paramref name="state"/>; cheap when nothing changed.</summary>
        public void Sync(CreatureEditorState state, bool showPegs)
        {
            CreatureBlueprint blueprint = state.Blueprint;
            bool newCreature = blueprint != shownBlueprint;
            if (newCreature)
            {
                shownBlueprint = blueprint;
                BodyScale = BodyScaleFor(blueprint.Spine);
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
            UpdateRings(state);
        }

        /// <summary>The material placed parts are drawn with (shared with palette thumbnails).</summary>
        public Material PartMaterial => partMaterial;

        // ---------- Animate tab ----------

        /// <summary>True while a clip is moving the creature off its rest pose.</summary>
        public bool IsAnimating => animating;

        /// <summary>
        /// Poses the creature <paramref name="time"/> seconds into <paramref name="clip"/> on top of the blueprint's rest
        /// pose; <see cref="CreatureAnimationClip.None"/> restores the rest pose exactly. Call after <see cref="Sync"/>.
        /// </summary>
        public void Animate(CreatureAnimationClip clip, float time)
        {
            if (clip == CreatureAnimationClip.None)
            {
                ResetAnimation();
                return;
            }
            animating = true;
            CreaturePoseOffset body = CreatureAnimationPose.Body(clip, time);
            // Turn round the body's middle, not the rig origin.
            Vector3 pivot = bodyMesh != null ? bodyMesh.bounds.center : Vector3.zero;
            Quaternion turn = Quaternion.Euler(body.Euler);
            animRoot.localRotation = turn;
            animRoot.localPosition = pivot - turn * pivot + body.Position * BodyScale;

            int count = Mathf.Min(parts.Count, Mathf.Min(restPoses.Count, placements.Count));
            for (int i = 0; i < count; i++)
            {
                Pose rest = restPoses[i];
                CreaturePoseOffset offset = CreatureAnimationPose.Part(clip, parts[i].Slot, time, placements[i].SpineT, parts[i].IsMirrorCopy);
                Vector3 position = rest.position + rest.rotation * (offset.Position * BodyScale);
                parts[i].transform.SetLocalPositionAndRotation(position, rest.rotation * Quaternion.Euler(offset.Euler));
            }
        }

        /// <summary>Puts the body and every part back on the exact blueprint pose.</summary>
        public void ResetAnimation()
        {
            if (!animating) return;
            animating = false;
            animRoot.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            int count = Mathf.Min(parts.Count, restPoses.Count);
            for (int i = 0; i < count; i++) parts[i].transform.SetLocalPositionAndRotation(restPoses[i].position, restPoses[i].rotation);
        }

        // ---------- Peg hover ----------

        /// <summary>Marks peg <paramref name="index"/> (or none, -1) as under the mouse: it swells a little.</summary>
        public void SetHoveredPeg(int index, CreatureEditorState state)
        {
            if (index == hoverPeg) return;
            hoverPeg = index;
            if (state != null && pegsShown) UpdatePegs(state, true);
        }

        // ---------- Drag-in preview ----------

        /// <summary>
        /// Shows <paramref name="partId"/> as it would land at (<paramref name="spineT"/>, <paramref name="angleDeg"/>) on
        /// <paramref name="spine"/>, with its mirrored twin when <paramref name="mirrored"/>, lightened as a ghost.
        /// </summary>
        public void ShowPreview(BodySpine spine, string partId, float spineT, float angleDeg, bool mirrored)
        {
            if (spine == null || !spine.IsValid || PartCatalog.Get(partId) == null)
            {
                HidePreview();
                return;
            }
            previewScratch ??= new CreatureBlueprint("Preview", SpeciesId.Dragonfly, spine);
            previewScratch.SetSpine(spine);
            while (previewScratch.AttachmentCount > 0) previewScratch.RemoveAttachment(0);
            if (!previewScratch.AddAttachment(new PartAttachment(partId, spineT, angleDeg, mirrored)))
            {
                HidePreview();
                return;
            }
            previewScratch.ExpandPlacements(previewPlacements);
            if (previewId != partId || previewMirrored != mirrored || previewParts.Count != previewPlacements.Count)
            {
                ClearPreviewVisuals();
                for (int i = 0; i < previewPlacements.Count; i++)
                {
                    CreaturePartVisual ghost = CreaturePartVisual.Create(partRoot, previewPlacements[i], partMaterial, BodyScale);
                    ghost.name = "Preview " + ghost.name;
                    ghost.Highlight(0.6f);
                    previewParts.Add(ghost);
                }
                previewId = partId;
                previewMirrored = mirrored;
            }
            for (int i = 0; i < previewParts.Count; i++)
            {
                previewParts[i].gameObject.SetActive(true);
                previewParts[i].Place(CreatureBodyMeshBuilder.PartPose(spine, previewPlacements[i]), previewPlacements[i].Scale);
            }
        }

        /// <summary>Hides the drag-in preview.</summary>
        public void HidePreview()
        {
            for (int i = 0; i < previewParts.Count; i++)
                if (previewParts[i] != null) previewParts[i].gameObject.SetActive(false);
        }

        private void ClearPreviewVisuals()
        {
            for (int i = 0; i < previewParts.Count; i++)
                if (previewParts[i] != null) Destroy(previewParts[i].gameObject);
            previewParts.Clear();
            previewId = null;
        }

        // ---------- Rotation rings ----------

        /// <summary>True while the selected part's rotation rings are drawn.</summary>
        public bool RingsShown => ringsShown;

        /// <summary>Which copy of a mirrored pair carries the rings (the one the player clicked).</summary>
        public void SetRingTarget(bool mirrorCopy) => ringOnMirror = mirrorCopy;

        /// <summary>True when the rings sit on the reflected copy of a pair.</summary>
        public bool RingOnMirrorCopy => ringOnMirror;

        /// <summary>Highlights the ring under the mouse (-1 none) and the one being dragged (-1 none).</summary>
        public void SetRingHighlight(int hovered, int active)
        {
            ringHover = hovered;
            ringActive = active;
        }

        /// <summary>World-space centre of the rings (the selected part's pivot).</summary>
        public Vector3 RingCenterWorld => transform.TransformPoint(ringCenter);

        /// <summary>World-space axis that ring <paramref name="axis"/> turns round.</summary>
        public Vector3 RingAxisWorld(CreatureRotationAxis axis) => transform.TransformDirection(ringRotation * CreatureRotationRing.LocalAxis(axis)).normalized;

        /// <summary>World-space radius of the rings.</summary>
        public float RingRadiusWorld => ringRadius * transform.lossyScale.x;

        /// <summary>
        /// The ring whose on-screen outline passes within <paramref name="maxPixels"/> of <paramref name="screen"/>
        /// (nearest wins), with the closest point on it in world space.
        /// </summary>
        public bool HitRing(Camera cam, Vector2 screen, float maxPixels, out CreatureRotationAxis axis, out Vector3 worldPoint)
        {
            axis = CreatureRotationAxis.Pitch;
            worldPoint = default;
            if (!ringsShown || cam == null) return false;
            float best = maxPixels;
            bool found = false;
            for (int k = 0; k < 3; k++)
            {
                FillRing((CreatureRotationAxis)k, ringScratch);
                Vector3 prevWorld = transform.TransformPoint(ringScratch[RingCorners - 1]);
                Vector3 prev = cam.WorldToScreenPoint(prevWorld);
                for (int i = 0; i < RingCorners; i++)
                {
                    Vector3 world = transform.TransformPoint(ringScratch[i]);
                    Vector3 p = cam.WorldToScreenPoint(world);
                    if (p.z > 0f && prev.z > 0f)
                    {
                        Vector2 a = prev, b = p;
                        Vector2 ab = b - a;
                        float t = ab.sqrMagnitude > 1e-6f ? Mathf.Clamp01(Vector2.Dot(screen - a, ab) / ab.sqrMagnitude) : 0f;
                        float d = Vector2.Distance(screen, a + ab * t);
                        if (d < best)
                        {
                            best = d;
                            found = true;
                            axis = (CreatureRotationAxis)k;
                            worldPoint = Vector3.Lerp(prevWorld, world, t);
                        }
                    }
                    prev = p;
                    prevWorld = world;
                }
            }
            return found;
        }

        private void UpdateRings(CreatureEditorState state)
        {
            CreaturePartVisual target = null;
            if (state.Selection == CreatureEditorSelection.Part)
            {
                for (int i = 0; i < parts.Count; i++)
                {
                    if (parts[i].SourceIndex != state.SelectedIndex) continue;
                    if (target == null || parts[i].IsMirrorCopy == ringOnMirror) target = parts[i];
                }
            }
            ringsShown = target != null;
            for (int k = 0; k < 3; k++) ringLines[k].enabled = ringsShown;
            if (!ringsShown) return;

            ringCenter = target.transform.localPosition;
            ringRotation = target.transform.localRotation;
            int key = state.SelectedIndex * 7919 + state.StructureRevision * 31 + (target.IsMirrorCopy ? 1 : 0) + Mathf.RoundToInt(state.SelectedPart.Scale * 1000f) * 104729;
            if (key != ringRadiusKey)
            {
                ringRadiusKey = key;
                ringRadius = MeasureRingRadius(target);
            }

            float width = Mathf.Max(0.004f, 0.012f * BodyScale);
            Color[] colors = { pitchRingColor, yawRingColor, rollRingColor };
            for (int k = 0; k < 3; k++)
            {
                FillRing((CreatureRotationAxis)k, ringPoints);
                ringLines[k].SetPositions(ringPoints);
                bool lit = k == ringActive || (ringActive < 0 && k == ringHover);
                ringLines[k].widthMultiplier = lit ? width * 1.9f : width;
                SetColor(ringMaterials[k], lit ? Color.Lerp(colors[k], Color.white, 0.45f) : colors[k]);
            }
        }

        private void FillRing(CreatureRotationAxis axis, Vector3[] into)
        {
            Vector3 n = ringRotation * CreatureRotationRing.LocalAxis(axis);
            Vector3 u = ringRotation * (axis == CreatureRotationAxis.Pitch ? Vector3.up : Vector3.right);
            Vector3 w = Vector3.Cross(n, u).normalized;
            for (int i = 0; i < into.Length; i++)
            {
                float a = i * Mathf.PI * 2f / into.Length;
                into[i] = ringCenter + (u * Mathf.Cos(a) + w * Mathf.Sin(a)) * ringRadius;
            }
        }

        private float MeasureRingRadius(CreaturePartVisual target)
        {
            float reach = 0f;
            Vector3 pivot = target.transform.position;
            foreach (Renderer r in target.GetComponentsInChildren<Renderer>())
            {
                Bounds b = r.bounds;
                reach = Mathf.Max(reach, Vector3.Distance(pivot, b.center) + b.extents.magnitude * 0.5f);
            }
            float scale = Mathf.Max(1e-4f, transform.lossyScale.x);
            return Mathf.Clamp(reach / scale * 0.9f, 0.07f * BodyScale, 0.5f * BodyScale);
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

        /// <summary>
        /// The peg under the pointer, forgivingly: a direct hit on a handle, or else the nearest visible handle whose
        /// centre is within <paramref name="pixelRadius"/> of <paramref name="screen"/> (or 1.6 handle radii on screen,
        /// whichever is larger), so a shrinking peg does not slip out from under the cursor.
        /// </summary>
        public bool FindPeg(Camera cam, Ray ray, Vector2 screen, float pixelRadius, out int index)
        {
            if (RaycastPeg(ray, out index, out _)) return true;
            index = -1;
            if (!pegsShown || cam == null) return false;
            float best = float.PositiveInfinity;
            for (int i = 0; i < pegHandles.Count; i++)
            {
                if (!pegHandles[i].gameObject.activeSelf) continue;
                float d = PegScreenDistance(cam, i, screen, out float handlePixels);
                if (d > Mathf.Max(pixelRadius, handlePixels * 1.6f) || d >= best) continue;
                best = d;
                index = i;
            }
            return index >= 0;
        }

        /// <summary>Pixels from <paramref name="screen"/> to peg <paramref name="index"/>'s handle centre (infinity when hidden or behind).</summary>
        public float PegScreenDistance(Camera cam, int index, Vector2 screen) => PegScreenDistance(cam, index, screen, out _);

        private float PegScreenDistance(Camera cam, int index, Vector2 screen, out float handlePixels)
        {
            handlePixels = 0f;
            if (cam == null || index < 0 || index >= pegHandles.Count || !pegHandles[index].gameObject.activeSelf) return float.PositiveInfinity;
            Transform handle = pegHandles[index];
            Vector3 centre = cam.WorldToScreenPoint(handle.position);
            if (centre.z <= 0f) return float.PositiveInfinity;
            Vector3 edge = cam.WorldToScreenPoint(handle.position + cam.transform.right * (handle.lossyScale.x * 0.5f));
            handlePixels = Vector2.Distance(centre, edge);
            return Vector2.Distance(centre, screen);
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
            CreatureBodyPattern.Apply(mesh, blueprint.Spine, blueprint.BodyPatternId);
            bodyFilter.sharedMesh = mesh;
            bodyCollider.sharedMesh = null;
            bodyCollider.sharedMesh = mesh;
            if (bodyMesh != null) Destroy(bodyMesh);
            bodyMesh = mesh;
            bodyPalette.SetPixels32(CreatureBodyPattern.PaletteColors(blueprint.BodyBaseColor, blueprint.BodyAccentColor));
            bodyPalette.Apply(false);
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
            restPoses.Clear();
            for (int i = 0; i < count; i++)
            {
                Pose pose = CreatureBodyMeshBuilder.PartPose(blueprint.Spine, placements[i]);
                restPoses.Add(pose);
                parts[i].Place(pose, placements[i].Scale);
            }
            RankLegs(count);
        }

        // ---------- Legs ----------

        private void RankLegs(int count)
        {
            legRanks.Clear();
            legTs.Clear();
            legParts.Clear();
            for (int i = 0; i < count; i++)
            {
                legRanks.Add(-1);
                if (!parts[i].IsLeg) continue;
                legParts.Add(i);
                legTs.Add(placements[i].SpineT);
            }
            CreatureWalkGait.RankFrontToBack(legTs, rankScratch);
            for (int k = 0; k < legParts.Count; k++) legRanks[legParts[k]] = rankScratch[k];
        }

        /// <summary>
        /// Reaches every leg (and any leg in the drag-in preview) from its attachment point down to the floor at
        /// <see cref="GroundY"/> through <see cref="CreatureLegGrounding"/>, and drives the feet for
        /// <paramref name="clip"/>: Walk steps them forward in the alternating <see cref="CreatureWalkGait"/>, Fly tucks
        /// them under the body, Bite reaches the front pair forward. Call every frame after <see cref="Sync"/> and
        /// <see cref="Animate"/>.
        /// </summary>
        public void UpdateLegs(CreatureAnimationClip clip, float time)
        {
            int count = Mathf.Min(parts.Count, Mathf.Min(placements.Count, legRanks.Count));
            for (int i = 0; i < count; i++)
                if (legRanks[i] >= 0 && parts[i] != null) GroundLeg(parts[i], legRanks[i], placements[i].Scale, clip, time);
            for (int i = 0; i < previewParts.Count && i < previewPlacements.Count; i++)
                if (previewParts[i] != null && previewParts[i].IsLeg && previewParts[i].gameObject.activeSelf)
                    GroundLeg(previewParts[i], 0, previewPlacements[i].Scale, CreatureAnimationClip.None, 0f);
        }

        private void GroundLeg(CreaturePartVisual leg, int rank, float partScale, CreatureAnimationClip clip, float time)
        {
            Transform t = leg.transform;
            Vector3 hip = t.position;
            float size = LegSizePerBodyScale * BodyScale * Mathf.Max(0.05f, partScale) * Mathf.Abs(transform.lossyScale.y);
            float sideSign = transform.InverseTransformPoint(hip).x;
            Vector3 side = transform.right * (Mathf.Abs(sideSign) > 1e-4f ? Mathf.Sign(sideSign) : leg.IsMirrorCopy ? -1f : 1f);
            float ground = groundY, step = 0f, lift = 0f;
            switch (clip)
            {
                case CreatureAnimationClip.Walk:
                    CreatureFootStep foot = CreatureWalkGait.Foot(time, rank, leg.IsMirrorCopy);
                    step = foot.Forward;
                    lift = foot.Lift;
                    break;
                case CreatureAnimationClip.Fly:
                    // Airborne: legs hang tucked under the body instead of reaching for the floor.
                    ground = hip.y - 0.55f * size;
                    break;
                case CreatureAnimationClip.Bite:
                    if (rank == 0)
                    {
                        float lunge = CreatureAnimationPose.BiteLunge(time);
                        step = 0.5f * lunge;
                        lift = 0.35f * Mathf.Max(0f, lunge);
                    }
                    break;
            }
            leg.PoseLeg(CreatureLegGrounding.Solve(hip, t.up, transform.forward, ground, size, step, lift, side));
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
                bool hovered = i == hoverPeg;
                pegHandles[i].localScale = Vector3.one * size * (selected ? 1.35f : hovered ? 1.2f : 1f);
                points[i] = local;
                Renderer r = pegHandles[i].GetComponent<Renderer>();
                r.GetPropertyBlock(block);
                Color c = selected ? pegSelectedColor : hovered ? Color.Lerp(pegColor, pegSelectedColor, 0.45f) : pegColor;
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

        /// <summary>The part size unit for <paramref name="spine"/>: its thickest peg over 0.15, held to 0.35-2.5.</summary>
        public static float BodyScaleFor(BodySpine spine)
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

        private static void SetColor(Material material, Color color)
        {
            if (material.HasProperty(BaseColorId)) material.SetColor(BaseColorId, color);
            if (material.HasProperty(ColorId)) material.SetColor(ColorId, color);
        }
    }
}
