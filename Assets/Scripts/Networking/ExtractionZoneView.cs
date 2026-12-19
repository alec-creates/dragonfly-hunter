using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// The look of one extraction zone in Style B: a soft light shaft over it, a ring of glowing pebbles and a point light.
    /// A Burrow is a dark mouth in the ground with a warm glow; a Canopy is a leaf perch on a stalk with a cool glow. Both
    /// stay faint by day and brighten through Dusk into Night, when getting out matters, and pulse while the local player
    /// channels in it. Built at run time from an <see cref="ExtractionSite"/>.
    /// </summary>
    public sealed class ExtractionZoneView : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly Color BurrowColor = new Color(1f, 0.72f, 0.35f);
        private static readonly Color CanopyColor = new Color(0.55f, 0.95f, 1f);
        private const int Pebbles = 8;
        private const float ShaftHeight = 9f;

        private static Mesh cone;

        private ExtractionSite site;
        private Light glow;
        private Renderer shaft;
        private Material pebbleMaterial;
        private Material bodyMaterial;
        private MaterialPropertyBlock block;
        private MarshDayCycle cycle;
        private Color tint;

        public ExtractionSite Site => site;

        /// <summary>Set each frame by <see cref="MarshExtraction"/>: the local player is channeling here.</summary>
        public bool Channeling { get; set; }

        /// <summary>Set by <see cref="MarshExtraction"/>: the local player's bug may leave through this zone.</summary>
        public bool UsableByLocal { get; set; } = true;

        /// <summary>Builds the zone's look; <paramref name="groundY"/> is the ground under it, where a perch's stalk stands.</summary>
        public static ExtractionZoneView Build(Transform parent, ExtractionSite site, float groundY)
        {
            var root = new GameObject(ExtractionZoneRules.Name(site.Kind));
            root.transform.SetParent(parent, false);
            root.transform.position = site.Position;
            ExtractionZoneView view = root.AddComponent<ExtractionZoneView>();
            view.Make(site, Mathf.Max(0.5f, site.Position.y - groundY));
            return view;
        }

        private void Make(ExtractionSite zone, float lift)
        {
            site = zone;
            bool canopy = zone.Kind == ExtractionZoneKind.Canopy;
            tint = canopy ? CanopyColor : BurrowColor;
            block = new MaterialPropertyBlock();
            cycle = FindAnyObjectByType<MarshDayCycle>();
            bodyMaterial = MakeMaterial(canopy ? new Color(0.28f, 0.45f, 0.24f) : new Color(0.06f, 0.05f, 0.04f), Color.black);
            pebbleMaterial = MakeMaterial(tint * 0.5f, tint * 1.6f);

            float ringY;
            if (canopy)
            {
                // A reed stalk up to a broad leaf: the perch to land on.
                Part(PrimitiveType.Cylinder, bodyMaterial, new Vector3(0f, -lift * 0.5f, 0f), new Vector3(0.18f, lift * 0.5f, 0.18f));
                Part(PrimitiveType.Sphere, bodyMaterial, new Vector3(0f, -0.35f, 0f), new Vector3(2.6f, 0.12f, 1.8f));
                ringY = -0.3f;
            }
            else
            {
                // The burrow's dark mouth, just proud of the ground.
                Part(PrimitiveType.Cylinder, bodyMaterial, new Vector3(0f, 0.03f, 0f), new Vector3(1.8f, 0.03f, 1.8f));
                ringY = 0.12f;
            }

            float ring = canopy ? 1.6f : zone.Radius * 0.7f;
            for (int i = 0; i < Pebbles; i++)
            {
                float a = i * Mathf.PI * 2f / Pebbles;
                Part(PrimitiveType.Sphere, pebbleMaterial, new Vector3(Mathf.Cos(a) * ring, ringY, Mathf.Sin(a) * ring), Vector3.one * 0.22f);
            }

            glow = new GameObject("Glow").AddComponent<Light>();
            glow.transform.SetParent(transform, false);
            glow.transform.localPosition = Vector3.up * 1.2f;
            glow.type = LightType.Point;
            glow.color = tint;
            glow.range = zone.Radius * 2.5f;
            glow.shadows = LightShadows.None;

            MakeShaft();
        }

        private void MakeShaft()
        {
            Material material = Resources.Load<Material>(LightShafts.ConeMaterialPath);
            if (material == null || material.shader == null || !material.shader.isSupported) return;
            if (cone == null) cone = LowPolyMesh.ShaftCone(7, 0.1f);
            var go = new GameObject("Shaft");
            go.transform.SetParent(transform, false);
            go.transform.localScale = new Vector3(site.Radius * 1.4f, ShaftHeight, site.Radius * 1.4f);
            go.AddComponent<MeshFilter>().sharedMesh = cone;
            shaft = go.AddComponent<MeshRenderer>();
            shaft.sharedMaterial = material;
            shaft.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            shaft.receiveShadows = false;
        }

        private void Part(PrimitiveType type, Material material, Vector3 local, Vector3 scale)
        {
            GameObject part = GameObject.CreatePrimitive(type);
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(transform, false);
            part.transform.localPosition = local;
            part.transform.localScale = scale;
            part.GetComponent<Renderer>().sharedMaterial = material;
        }

        private void LateUpdate()
        {
            RunPhase phase = cycle != null ? cycle.Phase : RunPhase.Midday;
            float strength = phase == RunPhase.Night ? 1f : phase == RunPhase.Dusk ? 0.8f : 0.35f;
            if (!UsableByLocal) strength *= 0.4f;
            if (Channeling) strength = Mathf.Min(1.3f, strength + 0.35f + Mathf.Sin(Time.time * 6f) * 0.15f);

            if (glow != null) glow.intensity = 2.4f * strength;
            if (shaft != null)
            {
                Color c = tint;
                c.a = 0.18f * strength;
                shaft.GetPropertyBlock(block);
                block.SetColor(BaseColorId, c);
                shaft.SetPropertyBlock(block);
            }
        }

        private void OnDestroy()
        {
            if (bodyMaterial != null) Destroy(bodyMaterial);
            if (pebbleMaterial != null) Destroy(pebbleMaterial);
        }

        private static Material MakeMaterial(Color color, Color emission)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            var material = new Material(shader != null ? shader : Shader.Find("Standard")) { name = "ExtractionZone", color = color };
            if (emission.maxColorComponent > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", emission);
            }
            return material;
        }
    }
}
