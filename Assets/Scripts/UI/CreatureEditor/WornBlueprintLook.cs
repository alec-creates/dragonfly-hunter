using System.Collections.Generic;
using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// Dresses a played bug in a saved Creature Editor blueprint, from its <see cref="BlueprintPayload"/>: the faceted body
    /// from <see cref="CreatureBodyMeshBuilder"/> painted with <see cref="CreatureBodyPattern"/> and the body base and
    /// accent colours, and every placed part (<see cref="CreaturePartVisual"/>, without colliders) at its
    /// <see cref="CreatureBodyMeshBuilder.PartPose"/> in its own colour. Only looks change: the new pieces hang under the
    /// bug's "Model" (so they follow its bob and bank, with the model's stance and scale undone, because a blueprint is
    /// built in body space), the species model and its <see cref="PartLooks"/> pieces are switched off with
    /// <see cref="Renderer.forceRenderingOff"/> (which the bugs' own show/hide through <see cref="Renderer.enabled"/> never
    /// touches), and the colliders, sockets, controllers and combat scripts stay as they are. An empty, unreadable or
    /// other-species payload shows the normal species model unchanged.
    /// The worn creature moves with the editor's Animate maths through <see cref="WornBugAnimator"/>, driven by how fast
    /// the bug actually moves (measured from its position, so owners and remote copies look alike) and whether it is near
    /// the ground: placed wings flap in flight, faster at speed; placed legs step in the tripod gait when it walks on the
    /// ground and tuck in the air; a still bug breathes. Legs reach the floor the editor's plinth stood them on.
    /// </summary>
    public sealed class WornBlueprintLook : MonoBehaviour
    {
        private const string ModelName = "Model";
        private const int Rings = 30;
        private const int Sides = 12;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static Material partMaterial;
        // Shared by every worn bug: the ground probe runs on the main thread, one bug at a time.
        private static readonly RaycastHit[] groundHits = new RaycastHit[8];

        /// <summary>A bug this close (m) above the surface under it counts as near the ground.</summary>
        public const float NearGroundHeight = 0.6f;

        private readonly List<Renderer> hidden = new List<Renderer>();
        private readonly List<PartPlacement> placements = new List<PartPlacement>();
        private readonly List<CreaturePartVisual> parts = new List<CreaturePartVisual>();
        private Transform root;
        private Transform animRoot;
        private Renderer bodyRenderer;
        private WornBugAnimator animator;
        private Vector3 bodyPivot;
        private float bodyScale = 1f;
        private bool canFly;
        private Vector3 lastPosition;
        private Mesh bodyMesh;
        private Material bodyMaterial;
        private Texture2D palette;
        private PartLooks looks;
        private string hiddenSignature;
        private string shown = "";

        /// <summary>True while a blueprint stands in for the species model.</summary>
        public bool IsWearing => root != null;

        public static WornBlueprintLook Ensure(GameObject bug)
        {
            if (bug == null) return null;
            return bug.TryGetComponent(out WornBlueprintLook look) ? look : bug.AddComponent<WornBlueprintLook>();
        }

        /// <summary>
        /// Shows <paramref name="payload"/> on this bug of <paramref name="species"/>, or the default model for empty text,
        /// a payload that does not decode, or a creature of another species. Cheap when the payload has not changed.
        /// </summary>
        public void Show(string payload, SpeciesId species)
        {
            payload ??= "";
            if (payload == shown) return;
            shown = payload;
            Clear();
            // Whatever is shown next, the bug's size changed: its follow camera measures it again.
            CreatureSize.Invalidate(gameObject);
            if (payload.Length == 0) return;
            if (!BlueprintPayload.TryDecode(payload, out CreatureBlueprint blueprint, out _) || blueprint.Species != species) return;
            canFly = species == SpeciesId.Dragonfly || species == SpeciesId.Moth;
            Build(blueprint);
        }

        /// <summary>The motion driving the worn creature, or null while the species model shows.</summary>
        public WornBugAnimator Animator => animator;

        private void LateUpdate()
        {
            if (root == null) return;
            // A new parts build adds species pieces under the model: switch those off too.
            if (looks == null) TryGetComponent(out looks);
            string signature = looks != null ? looks.Signature : null;
            if (!ReferenceEquals(signature, hiddenSignature)) HideDefault();
            Animate(Time.deltaTime);
        }

        private void Animate(float deltaTime)
        {
            Vector3 position = transform.position;
            Vector3 moved = position - lastPosition;
            lastPosition = position;
            // A hidden puppet has nothing to show, and a teleport (respawn) is not a speed.
            if (deltaTime <= 0f || animator == null || !bodyRenderer.enabled || moved.sqrMagnitude > 100f) return;

            float speed = moved.magnitude / deltaTime;
            float floor = MantisGround.FloorUnder(position, transform, Physics.DefaultRaycastLayers, float.NegativeInfinity, groundHits);
            bool nearGround = position.y - floor <= NearGroundHeight;
            animator.Tick(deltaTime, speed, WornBugAnimator.IsAirborne(canFly, nearGround, speed));

            CreaturePoseOffset body = animator.BodyOffset;
            Quaternion turn = Quaternion.Euler(body.Euler);
            animRoot.SetLocalPositionAndRotation(bodyPivot - turn * bodyPivot + body.Position * bodyScale, turn);

            int count = Mathf.Min(parts.Count, animator.PartCount);
            for (int i = 0; i < count; i++)
            {
                Pose pose = animator.PartPose(i, bodyScale);
                parts[i].transform.SetLocalPositionAndRotation(pose.position, pose.rotation);
            }
            float rootScale = Mathf.Abs(root.lossyScale.y);
            float plinthFloor = root.position.y - WornBugAnimator.StandHeight * rootScale;
            for (int i = 0; i < count; i++)
                if (animator.IsLeg(i)) GroundLeg(parts[i], i, plinthFloor, rootScale);
        }

        private void GroundLeg(CreaturePartVisual leg, int index, float plinthFloor, float rootScale)
        {
            Transform t = leg.transform;
            Vector3 hip = t.position;
            float size = CreatureEditorRig.LegSizePerBodyScale * bodyScale * Mathf.Max(0.05f, animator.PartScale(index)) * rootScale;
            float sideSign = root.InverseTransformPoint(hip).x;
            Vector3 side = root.right * (Mathf.Abs(sideSign) > 1e-4f ? Mathf.Sign(sideSign) : leg.IsMirrorCopy ? -1f : 1f);
            CreatureFootStep foot = animator.Foot(index);
            float floor = animator.LegFloor(hip.y, plinthFloor, size);
            leg.PoseLeg(CreatureLegGrounding.Solve(hip, t.up, root.forward, floor, size, foot.Forward, foot.Lift, side));
        }

        private void OnDestroy() => ReleaseAssets();

        private Transform Model
        {
            get
            {
                Transform model = transform.Find(ModelName);
                return model != null ? model : transform;
            }
        }

        private void Build(CreatureBlueprint blueprint)
        {
            Transform model = Model;
            bool visible = DefaultVisible(model);
            root = new GameObject(CreatureMeasure.BlueprintRootName).transform;
            root.SetParent(model, false);
            if (model != transform)
            {
                // The mantis model is pitched into its praying stance and scaled up; a blueprint already has its shape.
                root.localRotation = Quaternion.Inverse(model.localRotation);
                // A grown adult's extra size stays on (LifeGrowth); only the model's own scale is undone.
                Vector3 s = model.localScale / (TryGetComponent(out LifeGrowth growth) ? growth.VisualScale : 1f);
                root.localScale = new Vector3(Inverse(s.x), Inverse(s.y), Inverse(s.z));
            }

            // Body and parts hang off one pivot the motion turns, as on the editor rig.
            animRoot = new GameObject("Animated").transform;
            animRoot.SetParent(root, false);
            var body = new GameObject("Body");
            body.transform.SetParent(animRoot, false);
            bodyMesh = CreatureBodyMeshBuilder.Build(blueprint.Spine, Rings, Sides);
            CreatureBodyPattern.Apply(bodyMesh, blueprint.Spine, blueprint.BodyPatternId);
            body.AddComponent<MeshFilter>().sharedMesh = bodyMesh;
            palette = new Texture2D(CreatureBodyPattern.LevelCount, 1, TextureFormat.RGBA32, false)
            {
                name = "WornBlueprintPalette (runtime)",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            palette.SetPixels32(CreatureBodyPattern.PaletteColors(blueprint.BodyBaseColor, blueprint.BodyAccentColor));
            palette.Apply(false);
            bodyMaterial = new Material(PartMaterial()) { name = "WornBlueprintBody (runtime)" };
            if (bodyMaterial.HasProperty(BaseMapId)) bodyMaterial.SetTexture(BaseMapId, palette);
            if (bodyMaterial.HasProperty(MainTexId)) bodyMaterial.SetTexture(MainTexId, palette);
            if (bodyMaterial.HasProperty(BaseColorId)) bodyMaterial.SetColor(BaseColorId, Color.white);
            if (bodyMaterial.HasProperty(ColorId)) bodyMaterial.SetColor(ColorId, Color.white);
            bodyRenderer = body.AddComponent<MeshRenderer>();
            bodyRenderer.sharedMaterial = bodyMaterial;
            bodyPivot = bodyMesh.bounds.center;

            var partRoot = new GameObject("Parts").transform;
            partRoot.SetParent(animRoot, false);
            bodyScale = CreatureEditorRig.BodyScaleFor(blueprint.Spine);
            blueprint.ExpandPlacements(placements);
            parts.Clear();
            for (int i = 0; i < placements.Count; i++)
            {
                CreaturePartVisual part = CreaturePartVisual.Create(partRoot, placements[i], PartMaterial(), bodyScale, false);
                part.Place(CreatureBodyMeshBuilder.PartPose(blueprint.Spine, placements[i]), placements[i].Scale);
                parts.Add(part);
            }
            animator = new WornBugAnimator(blueprint);
            lastPosition = transform.position;

            int layer = gameObject.layer;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                r.gameObject.layer = layer;
                // Match the bug's current show/hide (a hidden puppet stays hidden).
                r.enabled = visible;
            }
            HideDefault();
        }

        private void HideDefault()
        {
            hiddenSignature = looks != null ? looks.Signature : null;
            foreach (Renderer r in Model.GetComponentsInChildren<Renderer>(true))
            {
                if (r.transform.IsChildOf(root) || r.forceRenderingOff) continue;
                r.forceRenderingOff = true;
                hidden.Add(r);
            }
        }

        private void Clear()
        {
            for (int i = 0; i < hidden.Count; i++)
                if (hidden[i] != null) hidden[i].forceRenderingOff = false;
            hidden.Clear();
            hiddenSignature = null;
            if (root != null)
            {
                // Out of the model at once: Destroy waits for the end of the frame.
                root.SetParent(null, false);
                Destroy(root.gameObject);
                root = null;
            }
            animRoot = null;
            bodyRenderer = null;
            animator = null;
            parts.Clear();
            ReleaseAssets();
        }

        private void ReleaseAssets()
        {
            if (bodyMesh != null) Destroy(bodyMesh);
            if (bodyMaterial != null) Destroy(bodyMaterial);
            if (palette != null) Destroy(palette);
            bodyMesh = null;
            bodyMaterial = null;
            palette = null;
        }

        private bool DefaultVisible(Transform model)
        {
            foreach (Renderer r in model.GetComponentsInChildren<Renderer>(true))
                if (root == null || !r.transform.IsChildOf(root)) return r.enabled;
            return true;
        }

        private static float Inverse(float value) => Mathf.Abs(value) > 1e-5f ? 1f / value : 1f;

        // One lit material for every worn part (colours go on per renderer through property blocks).
        private static Material PartMaterial()
        {
            if (partMaterial != null) return partMaterial;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            partMaterial = new Material(shader) { name = "WornBlueprintPart (runtime)", hideFlags = HideFlags.DontSave };
            return partMaterial;
        }
    }
}
