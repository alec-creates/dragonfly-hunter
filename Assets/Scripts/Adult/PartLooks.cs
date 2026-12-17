using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Shows a bug's parts on its model, so anyone can read a build at a glance. On the first build it finds the body's
    /// own pieces (the Model child, Head, Thorax or Body, the WingPivot wings and any Abdomen) and adds the attachment
    /// sockets from the design (EyeL/R, Mouth, ForelegL/R, AbdomenTip; the wing pivots are the WingRoot sockets). Each
    /// part is a placeholder made of primitives in the style <see cref="PartLookStyles"/> gives its look id. Works on the
    /// dragonfly and moth bodies alike, because every size is taken from the body wearing the part.
    /// Add it with <see cref="Ensure"/>; it builds only when <see cref="Apply"/> is called with a new set of ids.
    /// </summary>
    public class PartLooks : MonoBehaviour
    {
        private static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private readonly List<GameObject> pieces = new List<GameObject>();
        private readonly List<Wing> wings = new List<Wing>();
        private readonly CatalogPart[] parts = new CatalogPart[PartCatalog.SlotCount];
        private Transform model;
        private Transform head;
        private Transform thorax;
        private Renderer headRenderer;
        private Renderer thoraxRenderer;
        private Renderer nativeAbdomen;
        private readonly List<Renderer> bodyRenderers = new List<Renderer>();
        private Material baseMaterial;
        // The wings' own material (style B: the iridescent wing shader), so worn wings keep its sheen.
        private Material wingTemplate;
        private CreatureKind kind;
        private float fill;
        private Transform eyeL, eyeR, mouth, forelegL, forelegR, abdomenTip;
        private float bodyScale = 1f;
        private bool found;

        /// <summary>The part ids on show, in slot order and comma separated, or empty before the first build.</summary>
        public string Signature { get; private set; } = "";

        private struct Wing
        {
            public Transform Blade;
            public float Side;
            public bool Fore;
            public Vector3 Position;
            public Vector3 Scale;
            public Quaternion Rotation;
        }

        public static PartLooks Ensure(GameObject bug)
        {
            if (bug == null) return null;
            return bug.TryGetComponent(out PartLooks looks) ? looks : bug.AddComponent<PartLooks>();
        }

        /// <summary>
        /// Shows <paramref name="partIds"/> (slot order or any order; one per slot) on this <paramref name="body"/>.
        /// A missing or unknown id shows the body species' default part for that slot.
        /// </summary>
        public void Apply(SpeciesId body, IReadOnlyList<string> partIds)
        {
            kind = body == SpeciesId.Dragonfly ? CreatureKind.Dragonfly : body == SpeciesId.PrayingMantis ? CreatureKind.Mantis : CreatureKind.None;
            for (int i = 0; i < parts.Length; i++) parts[i] = null;
            int count = partIds == null ? 0 : partIds.Count;
            for (int i = 0; i < count; i++)
            {
                CatalogPart part = PartCatalog.Get(partIds[i]);
                if (part != null && parts[(int)part.Slot] == null) parts[(int)part.Slot] = part;
            }
            for (int i = 0; i < parts.Length; i++)
                if (parts[i] == null) parts[i] = PartCatalog.GetDefault(body, (PartSlot)i) ?? PartCatalog.GetDefault(SpeciesId.Dragonfly, (PartSlot)i);

            string signature = string.Join(",", System.Array.ConvertAll(parts, p => p.Id));
            if (signature == Signature) return;
            Signature = signature;
            Build();
        }

        private void Build()
        {
            if (!found) Find();
            if (model == null) return;
            for (int i = 0; i < pieces.Count; i++)
                if (pieces[i] != null) Destroy(pieces[i]);
            pieces.Clear();

            // Style B: the mantis's body carries a little of its own colour as emission, a fill so it reads as green
            // in shade and at night instead of a near-black blob. Eyes keep their own glint.
            fill = kind == CreatureKind.Mantis ? MarshPalette.Load().mantisFill : 0f;
            PartLookStyle colour = PartLookStyles.For(parts[(int)PartSlot.Coloration].LookId);
            Material skin = MaterialFor(colour.Color, colour.Glow * 0.2f, colour.Metal);
            for (int i = 0; i < bodyRenderers.Count; i++) bodyRenderers[i].sharedMaterial = skin;

            BuildWings(PartLookStyles.For(parts[(int)PartSlot.Wings].LookId), colour);
            string eyeLook = parts[(int)PartSlot.Eyes].LookId;
            BuildEyes(PartLookStyles.For(eyeLook), PartLookStyles.GlintsAtNight(eyeLook));
            BuildMouth(PartLookStyles.For(parts[(int)PartSlot.Mouth].LookId));
            BuildForelegs(PartLookStyles.For(parts[(int)PartSlot.Forelegs].LookId));
            BuildAbdomen(PartLookStyles.For(parts[(int)PartSlot.Abdomen].LookId), skin);
            BuildPattern(colour);
        }

        // ---------- Body and sockets ----------

        private void Find()
        {
            found = true;
            model = transform.Find("Model");
            if (model == null) return;
            head = model.Find("Head");
            thorax = model.Find("Thorax") ?? model.Find("Body");
            Transform abdomen = model.Find("Abdomen");
            if (head != null) headRenderer = head.GetComponent<Renderer>();
            if (thorax != null) thoraxRenderer = thorax.GetComponent<Renderer>();
            if (abdomen != null) nativeAbdomen = abdomen.GetComponent<Renderer>();
            baseMaterial = thoraxRenderer != null ? thoraxRenderer.sharedMaterial : headRenderer != null ? headRenderer.sharedMaterial : null;
            if (thoraxRenderer != null) bodyRenderers.Add(thoraxRenderer);
            if (headRenderer != null) bodyRenderers.Add(headRenderer);
            for (int i = 0; i < model.childCount; i++)
            {
                Transform child = model.GetChild(i);
                if (child.name == "Antenna" && child.TryGetComponent(out Renderer antenna)) bodyRenderers.Add(antenna);
            }
            // The part's abdomen replaces the body's own. Switched off as an object, so showing the bug again leaves it off.
            if (nativeAbdomen != null) nativeAbdomen.gameObject.SetActive(false);

            // The dragonfly thorax is 0.22 wide: every size below is in dragonfly units, scaled to this body.
            bodyScale = thorax != null ? thorax.localScale.x / 0.22f : 1f;
            FindWings();

            Vector3 h = head != null ? head.localPosition : new Vector3(0f, 0f, 0.3f * bodyScale);
            Vector3 hs = head != null ? head.localScale : Vector3.one * 0.2f * bodyScale;
            eyeL = Socket("EyeL", h + new Vector3(-hs.x * 0.36f, hs.y * 0.22f, hs.z * 0.12f));
            eyeR = Socket("EyeR", h + new Vector3(hs.x * 0.36f, hs.y * 0.22f, hs.z * 0.12f));
            mouth = Socket("Mouth", h + new Vector3(0f, -hs.y * 0.38f, hs.z * 0.42f));
            Vector3 t = thorax != null ? thorax.localPosition : Vector3.zero;
            float thoraxHalf = thorax != null ? thorax.localScale.y : 0.3f * bodyScale; // capsule height is 2 units on its side
            forelegL = Socket("ForelegL", t + new Vector3(-0.06f * bodyScale, -0.08f * bodyScale, thoraxHalf * 0.55f));
            forelegR = Socket("ForelegR", t + new Vector3(0.06f * bodyScale, -0.08f * bodyScale, thoraxHalf * 0.55f));
            abdomenTip = Socket("AbdomenTip", t + new Vector3(0f, 0f, -thoraxHalf * 0.75f));
        }

        private void FindWings()
        {
            for (int i = 0; i < model.childCount; i++)
            {
                Transform pivot = model.GetChild(i);
                if (!pivot.name.StartsWith("WingPivot")) continue;
                Transform blade = pivot.Find("Wing");
                if (blade == null) continue;
                if (wingTemplate == null && blade.TryGetComponent(out Renderer wingRenderer)) wingTemplate = wingRenderer.sharedMaterial;
                wings.Add(new Wing
                {
                    Blade = blade,
                    Side = pivot.localPosition.x < 0f ? -1f : 1f,
                    Fore = pivot.localPosition.z >= 0f,
                    Position = blade.localPosition,
                    Scale = blade.localScale,
                    Rotation = blade.localRotation,
                });
            }
        }

        private Transform Socket(string name, Vector3 localPosition)
        {
            Transform socket = model.Find(name);
            if (socket == null)
            {
                socket = new GameObject(name).transform;
                socket.SetParent(model, false);
            }
            socket.localPosition = localPosition;
            return socket;
        }

        // ---------- Slots ----------

        private void BuildWings(PartLookStyle style, PartLookStyle colour)
        {
            Material blade = MaterialFor(style.Color, style.Glow * 0.15f, style.Metal, wingTemplate);
            Material accent = MaterialFor(style.Accent, style.Glow, style.Metal);
            for (int i = 0; i < wings.Count; i++)
            {
                Wing wing = wings[i];
                if (wing.Blade == null) continue;
                float hind = wing.Fore ? 1f : 0.85f;
                Quaternion sweep = Quaternion.Euler(0f, wing.Side * style.Angle, 0f);
                wing.Blade.localPosition = sweep * (wing.Position * style.Length * hind);
                wing.Blade.localRotation = sweep * wing.Rotation;
                wing.Blade.localScale = new Vector3(wing.Scale.x * style.Length * hind, wing.Scale.y, wing.Scale.z * style.Width);
                if (wing.Blade.TryGetComponent(out Renderer renderer)) renderer.sharedMaterial = blade;

                // Details live in the blade's unit box: x along the span (tip at side * 0.5), z across it (front at +0.5).
                switch (style.Shape)
                {
                    case PartLookShape.EdgedWing:
                        Piece(PrimitiveType.Cube, wing.Blade, accent, "LeadingEdge", new Vector3(0f, 0f, 0.46f), new Vector3(1.02f, 1.6f, 0.14f));
                        break;
                    case PartLookShape.PointedWing:
                        Piece(PrimitiveType.Cube, wing.Blade, accent, "Tip", new Vector3(wing.Side * 0.46f, 0f, -0.1f), new Vector3(0.16f, 1.4f, 0.8f),
                            Quaternion.Euler(0f, 45f, 0f));
                        break;
                    case PartLookShape.FringedWing:
                        for (int f = 0; f < 5; f++)
                            Piece(PrimitiveType.Cube, wing.Blade, accent, "Fringe", new Vector3(-0.4f + f * 0.2f, 0f, -0.55f), new Vector3(0.09f, 1.2f, 0.3f));
                        break;
                }

                if (colour.Shape == PartLookShape.Veins)
                {
                    Material vein = MaterialFor(colour.Accent, colour.Glow, 0f);
                    Piece(PrimitiveType.Cube, wing.Blade, vein, "Vein", new Vector3(0f, 0f, -0.47f), new Vector3(1f, 1.5f, 0.07f));
                    Piece(PrimitiveType.Cube, wing.Blade, vein, "Vein", new Vector3(0f, 0f, 0.3f), new Vector3(0.9f, 1.5f, 0.05f));
                }
                else if (colour.Shape == PartLookShape.Eyespots && wing.Fore)
                {
                    Piece(PrimitiveType.Sphere, wing.Blade, MaterialFor(colour.Accent, colour.Glow, 0f), "Eyespot",
                        new Vector3(wing.Side * 0.12f, 0f, 0f), new Vector3(0.32f, 1.6f, 0.55f));
                    Piece(PrimitiveType.Sphere, wing.Blade, MaterialFor(new Color(0.1f, 0.1f, 0.12f), 0f, 0f), "EyespotPupil",
                        new Vector3(wing.Side * 0.12f, 0f, 0f), new Vector3(0.12f, 2f, 0.22f));
                }
                else if (colour.Shape == PartLookShape.Spots && wing.Fore)
                {
                    Material spot = MaterialFor(colour.Accent, 0f, 0f);
                    Piece(PrimitiveType.Sphere, wing.Blade, spot, "Spot", new Vector3(wing.Side * 0.2f, 0f, 0.15f), new Vector3(0.18f, 1.6f, 0.35f));
                    Piece(PrimitiveType.Sphere, wing.Blade, spot, "Spot", new Vector3(-wing.Side * 0.1f, 0f, -0.2f), new Vector3(0.14f, 1.6f, 0.3f));
                }
            }
        }

        private void BuildEyes(PartLookStyle style, bool glint)
        {
            float headWidth = head != null ? head.localScale.x : 0.3f * bodyScale;
            float size = headWidth * style.Length;
            Material eye = MaterialFor(style.Color, style.Glow, 0.3f, null);
            // Style B: a mantis's eyes only catch the light, a little more at night (EyeGlints drives the emission).
            if (glint) eye = EyeGlints.Track(eye);
            for (int s = -1; s <= 1; s += 2)
            {
                Transform socket = s < 0 ? eyeL : eyeR;
                Vector3 offset = Vector3.zero;
                if (style.Shape == PartLookShape.StalkEyes)
                {
                    Piece(PrimitiveType.Cube, socket, MaterialFor(style.Accent, 0f, 0f), "EyeStalk",
                        new Vector3(0f, size * 0.6f, 0f), new Vector3(size * 0.2f, size * 1.2f, size * 0.2f));
                    offset = new Vector3(s * size * 0.2f, size * 1.2f, 0f);
                }
                bool brow = style.Shape == PartLookShape.BrowEyes;
                Vector3 scale = brow ? new Vector3(size * 1.15f, size * 0.62f, size * 0.95f) : Vector3.one * size;
                Quaternion turn = Quaternion.Euler(0f, 0f, -s * style.Angle);
                if (style.Shape == PartLookShape.CornerEyes)
                {
                    // Out to the head's top corners and turned a little outward, bulging past its silhouette.
                    Vector3 hs = head != null ? head.localScale : Vector3.one * 0.2f * bodyScale;
                    offset = new Vector3(s * hs.x * 0.3f, hs.y * 0.26f, -hs.z * 0.04f);
                    turn = Quaternion.Euler(0f, s * 22f, -s * style.Angle);
                }
                Piece(PrimitiveType.Sphere, socket, eye, "Eye", offset, scale, turn);
                if (brow)
                    Piece(PrimitiveType.Cube, socket, MaterialFor(style.Accent, 0f, 0f), "Brow",
                        new Vector3(s * size * 0.08f, size * 0.36f, size * 0.12f), new Vector3(size * 1.25f, size * 0.2f, size * 0.7f),
                        Quaternion.Euler(0f, 0f, -s * (style.Angle + 8f)));
            }
        }

        private void BuildMouth(PartLookStyle style)
        {
            Material mat = MaterialFor(style.Color, style.Glow, 0.2f);
            float length = style.Length * bodyScale;
            float width = style.Width * bodyScale;
            switch (style.Shape)
            {
                case PartLookShape.Coil:
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * 80f * Mathf.Deg2Rad;
                        Piece(PrimitiveType.Sphere, mouth, mat, "Proboscis",
                            new Vector3(0f, -Mathf.Sin(a) * length * 0.5f, Mathf.Cos(a) * length * 0.5f), Vector3.one * width * 1.6f);
                    }
                    break;
                case PartLookShape.Tube:
                {
                    Quaternion down = Quaternion.Euler(style.Angle, 0f, 0f);
                    Piece(PrimitiveType.Cube, mouth, mat, "Proboscis", down * new Vector3(0f, 0f, length * 0.5f),
                        new Vector3(width, width, length), down);
                    break;
                }
                default:
                    for (int s = -1; s <= 1; s += 2)
                    {
                        Quaternion inward = Quaternion.Euler(10f, -s * style.Angle, 0f);
                        Piece(PrimitiveType.Cube, mouth, mat, "Jaw",
                            new Vector3(s * width * 1.2f, 0f, 0f) + inward * new Vector3(0f, 0f, length * 0.5f),
                            new Vector3(width, width * 0.7f, length), inward);
                    }
                    break;
            }
        }

        private void BuildForelegs(PartLookStyle style)
        {
            Material mat = MaterialFor(style.Color, style.Glow, 0f);
            Material accent = MaterialFor(style.Accent, 0f, 0f);
            float length = style.Length * bodyScale;
            float width = Mathf.Max(0.01f, style.Width * bodyScale);
            for (int s = -1; s <= 1; s += 2)
            {
                Transform socket = s < 0 ? forelegL : forelegR;
                float reach = style.Angle * Mathf.Deg2Rad;
                if (style.Shape == PartLookShape.RaptorLegs)
                {
                    BuildRaptorLeg(socket, s, mat, accent, length, width);
                    continue;
                }
                Vector3 dir = new Vector3(s * 0.25f, -Mathf.Cos(reach), Mathf.Sin(reach)).normalized;
                Piece(PrimitiveType.Cube, socket, mat, "Foreleg", dir * length * 0.5f, new Vector3(width, width, length), Quaternion.LookRotation(dir));
                if (style.Shape == PartLookShape.HookedLegs)
                {
                    Vector3 hook = new Vector3(0f, 0.4f, -1f).normalized;
                    Piece(PrimitiveType.Cube, socket, accent, "Hook", dir * length + hook * length * 0.15f,
                        new Vector3(width * 1.2f, width * 1.2f, length * 0.3f), Quaternion.LookRotation(hook));
                }
                else if (parts[(int)PartSlot.Forelegs].Id == "df_basket_legs")
                {
                    // The basket: spines along the leg, open toward the prey ahead.
                    for (int k = 1; k <= 2; k++)
                        Piece(PrimitiveType.Cube, socket, accent, "Spine", dir * length * (0.35f * k) + Vector3.forward * length * 0.08f,
                            new Vector3(width * 0.5f, width * 0.5f, length * 0.25f), Quaternion.LookRotation(Vector3.forward + Vector3.up * 0.3f));
                }
            }
        }

        /// <summary>
        /// A mantis's raptorial foreleg in the praying pose (style B, after the 05_mantis_grab concept): the coxa hangs
        /// forward and down from the prothorax, the spiked femur rises in front of the thorax, and the tibia folds back
        /// tight along the femur's underside with its spines facing in and the claw hooked up. Directions are in the
        /// model's space, which is pitched up into the stance, so the femur stands almost upright in the world.
        /// </summary>
        private void BuildRaptorLeg(Transform socket, int s, Material mat, Material accent, float length, float width)
        {
            Vector3 coxaDir = new Vector3(s * 0.15f, -0.80f, 0.58f).normalized;
            float coxaLength = length * 0.5f;
            Piece(PrimitiveType.Cube, socket, mat, "Coxa", coxaDir * coxaLength * 0.5f, new Vector3(width * 1.1f, width * 1.1f, coxaLength),
                Quaternion.LookRotation(coxaDir, Vector3.up));

            Vector3 hip = coxaDir * coxaLength;
            Vector3 femurDir = new Vector3(s * 0.06f, 0.42f, 0.90f).normalized;
            Quaternion femur = Quaternion.LookRotation(femurDir, Vector3.up);
            Piece(PrimitiveType.Cube, socket, mat, "Foreleg", hip + femurDir * length * 0.5f, new Vector3(width, width * 1.4f, length), femur);

            // Folded back down along the femur's underside, angled a little away from it.
            Vector3 knee = hip + femurDir * length + femur * new Vector3(0f, -width * 0.55f, 0f);
            Vector3 tibiaDir = femur * new Vector3(0f, -0.28f, -1f).normalized;
            float tibiaLength = length * 0.8f;
            Piece(PrimitiveType.Cube, socket, accent, "Forearm", knee + tibiaDir * tibiaLength * 0.5f,
                new Vector3(width * 0.8f, width * 0.8f, tibiaLength), Quaternion.LookRotation(tibiaDir, femur * Vector3.up));
        }

        private void BuildAbdomen(PartLookStyle style, Material skin)
        {
            Material accent = MaterialFor(style.Accent, style.Glow, 0f);
            float length = style.Length * bodyScale;
            float width = style.Width * bodyScale;
            switch (style.Shape)
            {
                case PartLookShape.Plump:
                {
                    var size = new Vector3(0.18f * width, 0.16f * width, 0.38f * length);
                    Piece(PrimitiveType.Sphere, abdomenTip, skin, "Abdomen", new Vector3(0f, -0.01f, -size.z * 0.45f), size);
                    if (style.Glow > 0f) // pollen flecks
                        for (int i = 0; i < 6; i++)
                            Piece(PrimitiveType.Sphere, abdomenTip, accent, "Pollen",
                                new Vector3((i % 2 == 0 ? -1f : 1f) * size.x * 0.4f, size.y * 0.35f, -size.z * (0.15f + i * 0.12f)), Vector3.one * 0.035f * bodyScale);
                    break;
                }
                case PartLookShape.Leaf:
                    Piece(PrimitiveType.Cube, abdomenTip, skin, "Abdomen", new Vector3(0f, 0f, -0.4f * length),
                        new Vector3(0.07f * width, 0.025f * bodyScale, 0.8f * length), Quaternion.identity);
                    break;
                default:
                {
                    float thick = 0.07f * width;
                    float span = 1.1f * length;
                    Piece(PrimitiveType.Cube, abdomenTip, skin, "Abdomen", new Vector3(0f, 0f, -span * 0.5f), new Vector3(thick, thick, span));
                    if (style.Shape == PartLookShape.Banded)
                        for (int i = 0; i < 4; i++)
                            Piece(PrimitiveType.Cube, abdomenTip, accent, "Band", new Vector3(0f, 0f, -span * (0.2f + i * 0.2f)),
                                new Vector3(thick * 1.12f, thick * 1.12f, span * 0.06f));
                    break;
                }
            }
        }

        private void BuildPattern(PartLookStyle colour)
        {
            if (colour.Shape != PartLookShape.Spots || thorax == null) return;
            Material spot = MaterialFor(colour.Accent, 0f, 0f);
            float r = thorax.localScale.x;
            for (int i = 0; i < 3; i++)
                Piece(PrimitiveType.Sphere, model, spot, "Spot",
                    thorax.localPosition + new Vector3((i - 1) * r * 0.25f, r * 0.42f, (1 - i) * r * 0.35f), new Vector3(r * 0.3f, r * 0.12f, r * 0.3f));
        }

        // ---------- Pieces and materials ----------

        private GameObject Piece(PrimitiveType type, Transform parent, Material mat, string name, Vector3 position, Vector3 scale) =>
            Piece(type, parent, mat, name, position, scale, Quaternion.identity);

        private GameObject Piece(PrimitiveType type, Transform parent, Material mat, string name, Vector3 position, Vector3 scale, Quaternion rotation)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = name;
            // Style B: the creature's own modelled piece where it has one, else the faceted primitive.
            // TODO(style B): eyes, jaws, proboscis, spines and the non-default abdomen shapes are still faceted
            // primitives; give them modelled meshes in CreatureMeshSet when they get their art pass.
            Mesh styled = CreatureSkin.PieceMesh(kind, name);
            go.GetComponent<MeshFilter>().sharedMesh = styled != null ? styled : LowPolyMesh.Primitive(type);
            // Looks only: a part must never bump, catch or block anything.
            Collider collider = go.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            go.layer = gameObject.layer;
            Renderer renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = mat;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            pieces.Add(go);
            return go;
        }

        /// <summary>One shared material per colour, glow and finish, cloned from the body's own so it keeps its shader.</summary>
        private Material MaterialFor(Color color, float glow, float metal) => MaterialFor(color, Mathf.Max(glow, fill), metal, null);

        /// <summary>As above, cloned from <paramref name="template"/> when given (the wing's own, see-through material).</summary>
        private Material MaterialFor(Color color, float glow, float metal, Material template)
        {
            Material source = template != null ? template : baseMaterial;
            string key = ColorUtility.ToHtmlStringRGB(color) + "/" + glow.ToString("0.00") + "/" + metal.ToString("0.00") +
                         (template != null ? "/" + template.name : "");
            if (materials.TryGetValue(key, out Material cached) && cached != null) return cached;
            Material material = source != null ? new Material(source) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.name = "PartLook " + key;
            // A see-through template keeps its own alpha.
            if (template != null && template.HasProperty(BaseColorId)) color.a = template.GetColor(BaseColorId).a;
            if (material.HasProperty(BaseColorId)) material.SetColor(BaseColorId, color);
            if (material.HasProperty(ColorId)) material.SetColor(ColorId, color);
            if (material.HasProperty(MetallicId)) material.SetFloat(MetallicId, metal);
            if (material.HasProperty(SmoothnessId)) material.SetFloat(SmoothnessId, 0.35f + metal * 0.5f);
            if (glow > 0f && material.HasProperty(EmissionId))
            {
                material.EnableKeyword("_EMISSION");
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                material.SetColor(EmissionId, color * glow);
            }
            else material.DisableKeyword("_EMISSION");
            materials[key] = material;
            return material;
        }
    }
}
