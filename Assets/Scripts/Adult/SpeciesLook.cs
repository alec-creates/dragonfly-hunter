using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Finishes a bug's species model. The models carry the body, legs and wings; this adds what they leave out (eyes,
    /// mouth, forelegs and abdomen), sets the wings' outline and gives everything the species' colours, so a bug looks the
    /// same whether a player or an NPC wears it. One fixed look per species, built once. Sizes are taken from the body.
    /// <see cref="MorphLook"/> finds the pieces by name to recolour them. Add with <see cref="Ensure"/>.
    /// </summary>
    public class SpeciesLook : MonoBehaviour
    {
        private const float EyeMetal = 0.3f;
        private const float MouthMetal = 0.2f;
        /// <summary>Hind wings are this much shorter than the fore wings.</summary>
        private const float HindWingLength = 0.85f;
        private static readonly Color Dark = new Color(0.12f, 0.10f, 0.09f);
        private static readonly Color MothTan = new Color(0.80f, 0.72f, 0.55f);
        private static readonly Color MothBrown = new Color(0.55f, 0.45f, 0.32f);

        private static readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ColorId = Shader.PropertyToID("_Color");
        private static readonly int MetallicId = Shader.PropertyToID("_Metallic");
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        private Transform model;
        private Transform head;
        private Transform thorax;
        private Material baseMaterial;
        private CreatureKind kind;
        // Emission under every body colour: only the mantis has one, so it reads as green in shade and at night.
        private float fill;
        private Vector3 headScale;
        private float bodyScale = 1f;
        private Transform eyeL, eyeR, mouth, forelegL, forelegR, abdomenTip;

        /// <summary>True once the pieces are on the model.</summary>
        public bool IsDressed { get; private set; }

        public static SpeciesLook Ensure(GameObject bug)
        {
            if (bug == null) return null;
            return bug.TryGetComponent(out SpeciesLook look) ? look : bug.AddComponent<SpeciesLook>();
        }

        /// <summary>Puts <paramref name="species"/>' look on this body's "Model" child. Does nothing the second time.</summary>
        public void Dress(SpeciesId species)
        {
            if (IsDressed) return;
            model = transform.Find("Model");
            if (model == null) return;
            IsDressed = true;
            // The sockets are placed from the head and thorax, which must not be caught mid-pose.
            if (TryGetComponent(out DragonflyAnimator animator)) animator.Rest();
            FindBody();
            MarshPalette palette = MarshPalette.Load();
            switch (species)
            {
                case SpeciesId.PrayingMantis: DressMantis(palette); break;
                case SpeciesId.Moth: DressMoth(); break;
                default: DressDragonfly(palette); break;
            }
            CreatureSize.Invalidate(gameObject);
        }

        // ---------- Species ----------

        private void DressDragonfly(MarshPalette palette)
        {
            kind = CreatureKind.Dragonfly;
            Material skin = MaterialFor(palette.dragonflyBody, 0.01f, 0.6f);
            PaintBody(skin);
            Color wing = palette.dragonflyWing;
            ShapeWings(new Color(wing.r, wing.g, wing.b, 1f), 1f, 1f, 0f);
            RoundEyes(palette.dragonflyEyes, 0.62f);
            Jaws(new Color(0.30f, 0.22f, 0.12f), 0.10f, 0.04f, 20f);

            Material leg = MaterialFor(Dark, 0f, 0f);
            float length = 0.30f * bodyScale;
            float width = 0.025f * bodyScale;
            for (int s = -1; s <= 1; s += 2)
            {
                Transform socket = s < 0 ? forelegL : forelegR;
                Vector3 dir = StraightLeg(socket, s, leg, length, width, 55f);
                // The catch basket: spines along the leg, open toward the prey ahead.
                for (int k = 1; k <= 2; k++)
                    Piece(PrimitiveType.Cube, socket, leg, "Spine", dir * length * (0.35f * k) + Vector3.forward * length * 0.08f,
                        new Vector3(width * 0.5f, width * 0.5f, length * 0.25f), Quaternion.LookRotation(Vector3.forward + Vector3.up * 0.3f));
            }

            float thick = 0.07f * bodyScale;
            float span = 1.1f * bodyScale;
            CreatureSkin.SplitAbdomen(Piece(PrimitiveType.Cube, abdomenTip, skin, "Abdomen", new Vector3(0f, 0f, -span * 0.5f),
                new Vector3(thick, thick, span), Quaternion.identity), kind);
        }

        private void DressMantis(MarshPalette palette)
        {
            kind = CreatureKind.Mantis;
            fill = palette.mantisFill;
            Material skin = MaterialFor(palette.mantisBody, 0f, 0f);
            PaintBody(skin);
            ShapeWings(palette.mantisWing, 0.45f, 0.9f, 55f);

            // Big compound eyes out at the head's top corners, turned a little outward and bulging past its silhouette.
            // They are dark and only catch the light, a little more at night (EyeGlints drives the emission).
            Material eye = EyeGlints.Track(MaterialFor(palette.mantisEyes, 0f, EyeMetal, null));
            for (int s = -1; s <= 1; s += 2)
                Piece(PrimitiveType.Sphere, s < 0 ? eyeL : eyeR, eye, "Eye",
                    new Vector3(s * headScale.x * 0.3f, headScale.y * 0.26f, -headScale.z * 0.04f), Vector3.one * headScale.x * 0.36f,
                    Quaternion.Euler(0f, s * 22f, s * 14f));
            Jaws(new Color(0.35f, 0.45f, 0.15f), 0.12f, 0.05f, 30f);

            Material tibia = MaterialFor(new Color(0.25f, 0.35f, 0.10f), 0f, 0f);
            for (int s = -1; s <= 1; s += 2)
                RaptorLeg(s < 0 ? forelegL : forelegR, s, skin, tibia, 0.34f * bodyScale, 0.05f * bodyScale);

            float length = 0.8f * bodyScale;
            CreatureSkin.SplitAbdomen(Piece(PrimitiveType.Cube, abdomenTip, skin, "Abdomen", new Vector3(0f, 0f, -0.4f * length),
                new Vector3(0.07f * 2.6f * bodyScale, 0.025f * bodyScale, 0.8f * length), Quaternion.identity), kind);
            PaintAddedLegs(skin);
        }

        /// <summary>Walking legs the skin gave a body that had none (the NPC mantis) take the body's colour. Legs the body came with keep theirs.</summary>
        private void PaintAddedLegs(Material skin)
        {
            if (model.Find(CreatureJoints.LegName(0)) != null) return;
            for (int i = 0; i < model.childCount; i++)
            {
                Transform child = model.GetChild(i);
                bool isLeg = child.name.StartsWith(MantisLegs.MiddlePrefix, System.StringComparison.Ordinal)
                             || child.name.StartsWith(MantisLegs.HindPrefix, System.StringComparison.Ordinal);
                if (isLeg && child.TryGetComponent(out Renderer leg)) leg.sharedMaterial = skin;
            }
        }

        private void DressMoth()
        {
            kind = CreatureKind.None;
            Material skin = MaterialFor(MothBrown, 0f, 0f);
            PaintBody(skin);
            ShapeWings(MothTan, 0.85f, 1.6f, 0f);
            RoundEyes(new Color(0.08f, 0.07f, 0.07f), 0.42f);

            // The coiled proboscis.
            Material coil = MaterialFor(new Color(0.45f, 0.30f, 0.18f), 0f, MouthMetal);
            float radius = 0.04f * bodyScale;
            for (int i = 0; i < 4; i++)
            {
                float a = i * 80f * Mathf.Deg2Rad;
                Piece(PrimitiveType.Sphere, mouth, coil, "Proboscis", new Vector3(0f, -Mathf.Sin(a) * radius, Mathf.Cos(a) * radius),
                    Vector3.one * 0.032f * bodyScale, Quaternion.identity);
            }

            Material leg = MaterialFor(new Color(0.30f, 0.24f, 0.18f), 0f, 0f);
            float length = 0.22f * bodyScale;
            float width = 0.015f * bodyScale;
            Vector3 hook = new Vector3(0f, 0.4f, -1f).normalized;
            for (int s = -1; s <= 1; s += 2)
            {
                Transform socket = s < 0 ? forelegL : forelegR;
                Vector3 dir = StraightLeg(socket, s, leg, length, width, 30f);
                Piece(PrimitiveType.Cube, socket, leg, "Hook", dir * length + hook * length * 0.15f,
                    new Vector3(width * 1.2f, width * 1.2f, length * 0.3f), Quaternion.LookRotation(hook));
            }

            Vector3 belly = new Vector3(0.18f, 0.16f, 0.38f) * bodyScale;
            Piece(PrimitiveType.Sphere, abdomenTip, skin, "Abdomen", new Vector3(0f, -0.01f, -belly.z * 0.45f), belly, Quaternion.identity);
            MottleBody();
        }

        // ---------- Body and sockets ----------

        private void FindBody()
        {
            head = model.Find("Head");
            thorax = model.Find("Thorax");
            if (thorax == null) thorax = model.Find("Body");
            if (thorax != null && thorax.TryGetComponent(out Renderer chest)) baseMaterial = chest.sharedMaterial;
            else if (head != null && head.TryGetComponent(out Renderer face)) baseMaterial = face.sharedMaterial;
            // The abdomen built here replaces the body's own. Switched off as an object, so showing the bug again leaves it off.
            Transform abdomen = model.Find("Abdomen");
            if (abdomen != null) abdomen.gameObject.SetActive(false);

            // The dragonfly thorax is 0.22 wide: every size here is in dragonfly units, scaled to this body.
            bodyScale = thorax != null ? thorax.localScale.x / 0.22f : 1f;
            Vector3 h = head != null ? head.localPosition : new Vector3(0f, 0f, 0.3f * bodyScale);
            headScale = head != null ? head.localScale : Vector3.one * 0.2f * bodyScale;
            eyeL = Socket("EyeL", h + new Vector3(-headScale.x * 0.36f, headScale.y * 0.22f, headScale.z * 0.12f));
            eyeR = Socket("EyeR", h + new Vector3(headScale.x * 0.36f, headScale.y * 0.22f, headScale.z * 0.12f));
            mouth = Socket("Mouth", h + new Vector3(0f, -headScale.y * 0.38f, headScale.z * 0.42f));
            Vector3 t = thorax != null ? thorax.localPosition : Vector3.zero;
            float thoraxHalf = thorax != null ? thorax.localScale.y : 0.3f * bodyScale; // capsule height is 2 units on its side
            forelegL = Socket("ForelegL", t + new Vector3(-0.06f * bodyScale, -0.08f * bodyScale, thoraxHalf * 0.55f));
            forelegR = Socket("ForelegR", t + new Vector3(0.06f * bodyScale, -0.08f * bodyScale, thoraxHalf * 0.55f));
            abdomenTip = Socket("AbdomenTip", t + new Vector3(0f, 0f, -thoraxHalf * 0.75f));
        }

        private Transform Socket(string socketName, Vector3 localPosition)
        {
            Transform socket = model.Find(socketName);
            if (socket == null)
            {
                socket = new GameObject(socketName).transform;
                socket.SetParent(model, false);
            }
            socket.localPosition = localPosition;
            return socket;
        }

        private void PaintBody(Material skin)
        {
            if (thorax != null && thorax.TryGetComponent(out Renderer chest)) chest.sharedMaterial = skin;
            if (head != null && head.TryGetComponent(out Renderer face)) face.sharedMaterial = skin;
            for (int i = 0; i < model.childCount; i++)
            {
                Transform child = model.GetChild(i);
                if (child.name == "Antenna" && child.TryGetComponent(out Renderer antenna)) antenna.sharedMaterial = skin;
            }
        }

        // ---------- Shared shapes ----------

        /// <summary>Stretches the model's own wing blades to the species' span, chord and sweep (degrees back), and tints them.</summary>
        private void ShapeWings(Color color, float span, float chord, float sweepDegrees)
        {
            Material material = null;
            for (int i = 0; i < model.childCount; i++)
            {
                Transform pivot = model.GetChild(i);
                Transform blade = pivot.name.StartsWith("WingPivot", System.StringComparison.Ordinal) ? pivot.Find("Wing") : null;
                if (blade == null) continue;
                float side = pivot.localPosition.x < 0f ? -1f : 1f;
                bool fore = pivot.localPosition.z >= 0f;
                float length = span * (fore ? 1f : HindWingLength);
                Quaternion sweep = Quaternion.Euler(0f, side * sweepDegrees, 0f);
                Vector3 scale = blade.localScale;
                blade.localPosition = sweep * (blade.localPosition * length);
                blade.localRotation = sweep * blade.localRotation;
                blade.localScale = new Vector3(scale.x * length, scale.y, scale.z * chord);
                if (!blade.TryGetComponent(out Renderer renderer)) continue;
                // Cloned from the wings' own material (style B: the iridescent wing shader), so they keep its sheen.
                if (material == null) material = MaterialFor(color, 0f, 0f, renderer.sharedMaterial);
                renderer.sharedMaterial = material;
            }
        }

        private void RoundEyes(Color color, float size)
        {
            Material eye = MaterialFor(color, 0f, EyeMetal, null);
            for (int s = -1; s <= 1; s += 2)
                Piece(PrimitiveType.Sphere, s < 0 ? eyeL : eyeR, eye, "Eye", Vector3.zero, Vector3.one * headScale.x * size, Quaternion.identity);
        }

        private void Jaws(Color color, float length, float width, float inwardDegrees)
        {
            Material material = MaterialFor(color, 0f, MouthMetal);
            length *= bodyScale;
            width *= bodyScale;
            for (int s = -1; s <= 1; s += 2)
            {
                Quaternion inward = Quaternion.Euler(10f, -s * inwardDegrees, 0f);
                Piece(PrimitiveType.Cube, mouth, material, "Jaw", new Vector3(s * width * 1.2f, 0f, 0f) + inward * new Vector3(0f, 0f, length * 0.5f),
                    new Vector3(width, width * 0.7f, length), inward);
            }
        }

        /// <summary>One straight foreleg reaching <paramref name="forwardDegrees"/> forward of down. Returns its direction.</summary>
        private Vector3 StraightLeg(Transform socket, int side, Material material, float length, float width, float forwardDegrees)
        {
            float reach = forwardDegrees * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(side * 0.25f, -Mathf.Cos(reach), Mathf.Sin(reach)).normalized;
            Piece(PrimitiveType.Cube, socket, material, "Foreleg", dir * length * 0.5f, new Vector3(width, width, length), Quaternion.LookRotation(dir));
            return dir;
        }

        /// <summary>
        /// A mantis's raptorial foreleg in the praying pose (style B, after the 05_mantis_grab concept): the coxa hangs
        /// forward and down from the prothorax, the spiked femur rises in front of the thorax, and the tibia folds back
        /// tight along the femur's underside with its spines facing in and the claw hooked up. Directions are in the
        /// model's space, which is pitched up into the stance, so the femur stands almost upright in the world.
        /// </summary>
        private void RaptorLeg(Transform socket, int side, Material skin, Material tibia, float length, float width)
        {
            Vector3 coxaDir = new Vector3(side * 0.15f, -0.80f, 0.58f).normalized;
            float coxaLength = length * 0.5f;
            Piece(PrimitiveType.Cube, socket, skin, "Coxa", coxaDir * coxaLength * 0.5f, new Vector3(width * 1.1f, width * 1.1f, coxaLength),
                Quaternion.LookRotation(coxaDir, Vector3.up));

            Vector3 hip = coxaDir * coxaLength;
            Vector3 femurDir = new Vector3(side * 0.06f, 0.42f, 0.90f).normalized;
            Quaternion femur = Quaternion.LookRotation(femurDir, Vector3.up);
            Piece(PrimitiveType.Cube, socket, skin, "Foreleg", hip + femurDir * length * 0.5f, new Vector3(width, width * 1.4f, length), femur);

            // Folded back down along the femur's underside, angled a little away from it.
            Vector3 knee = hip + femurDir * length + femur * new Vector3(0f, -width * 0.55f, 0f);
            Vector3 tibiaDir = femur * new Vector3(0f, -0.28f, -1f).normalized;
            float tibiaLength = length * 0.8f;
            Piece(PrimitiveType.Cube, socket, tibia, "Forearm", knee + tibiaDir * tibiaLength * 0.5f,
                new Vector3(width * 0.8f, width * 0.8f, tibiaLength), Quaternion.LookRotation(tibiaDir, femur * Vector3.up));
        }

        /// <summary>The moth's dark mottling: two spots on each fore wing and three across the back.</summary>
        private void MottleBody()
        {
            Material spot = MaterialFor(new Color(0.30f, 0.22f, 0.14f), 0f, 0f);
            for (int i = 0; i < model.childCount; i++)
            {
                Transform pivot = model.GetChild(i);
                if (!pivot.name.StartsWith("WingPivot", System.StringComparison.Ordinal) || pivot.localPosition.z < 0f) continue;
                Transform blade = pivot.Find("Wing");
                if (blade == null) continue;
                // In the blade's unit box: x along the span (tip at side * 0.5), z across it (front at +0.5).
                float side = pivot.localPosition.x < 0f ? -1f : 1f;
                Piece(PrimitiveType.Sphere, blade, spot, "Spot", new Vector3(side * 0.2f, 0f, 0.15f), new Vector3(0.18f, 1.6f, 0.35f), Quaternion.identity);
                Piece(PrimitiveType.Sphere, blade, spot, "Spot", new Vector3(-side * 0.1f, 0f, -0.2f), new Vector3(0.14f, 1.6f, 0.3f), Quaternion.identity);
            }
            if (thorax == null) return;
            float r = thorax.localScale.x;
            for (int i = 0; i < 3; i++)
                Piece(PrimitiveType.Sphere, model, spot, "Spot",
                    thorax.localPosition + new Vector3((i - 1) * r * 0.25f, r * 0.42f, (1 - i) * r * 0.35f), new Vector3(r * 0.3f, r * 0.12f, r * 0.3f), Quaternion.identity);
        }

        // ---------- Pieces and materials ----------

        private Transform Piece(PrimitiveType type, Transform parent, Material material, string pieceName, Vector3 position, Vector3 scale, Quaternion rotation)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = pieceName;
            // Style B: the creature's own modelled piece where it has one, else the faceted primitive.
            // TODO(style B): eyes, jaws, proboscis and spines are still faceted primitives; give them modelled meshes in
            // CreatureMeshSet when they get their art pass.
            Mesh styled = CreatureSkin.PieceMesh(kind, pieceName);
            go.GetComponent<MeshFilter>().sharedMesh = styled != null ? styled : LowPolyMesh.Primitive(type);
            // Looks only: a piece must never bump, catch or block anything.
            Collider collider = go.GetComponent<Collider>();
            collider.enabled = false;
            Destroy(collider);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localRotation = rotation;
            go.transform.localScale = scale;
            go.layer = gameObject.layer;
            Renderer renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        /// <summary>One shared material per colour, glow and finish, cloned from the body's own so it keeps its shader.</summary>
        private Material MaterialFor(Color color, float glow, float metal) => MaterialFor(color, Mathf.Max(glow, fill), metal, null);

        /// <summary>As above without the body's fill, cloned from <paramref name="template"/> when given (the wing's own, see-through material).</summary>
        private Material MaterialFor(Color color, float glow, float metal, Material template)
        {
            Material source = template != null ? template : baseMaterial;
            string key = ColorUtility.ToHtmlStringRGB(color) + "/" + glow.ToString("0.00") + "/" + metal.ToString("0.00") +
                         (template != null ? "/" + template.name : "");
            if (materials.TryGetValue(key, out Material cached) && cached != null) return cached;
            Material material = source != null ? new Material(source) : new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.name = "SpeciesLook " + key;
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
