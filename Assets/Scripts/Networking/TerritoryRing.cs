using DragonflyHunter.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// The apex territory in the world: a low curtain of light around the circle and a ring of drifting motes over the
    /// ground. Hidden until it matters: faint for a local Apex Elder, brighter while it claims, and a slow gold shimmer while
    /// anyone wears the crown. Built from code at run time.
    /// </summary>
    public sealed class TerritoryRing : MonoBehaviour
    {
        private const int Motes = 20;
        private const int CurtainSides = 32;
        private const float CurtainHeight = 2.4f;
        private const float MoteSize = 0.16f;
        private const float MoteHeight = 0.7f;
        private const float FadePerSecond = 0.8f;
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly Color Gold = new Color(1f, 0.82f, 0.38f);

        private readonly Transform[] motes = new Transform[Motes];
        private readonly Vector3[] motesAt = new Vector3[Motes];
        private Renderer curtain;
        private Mesh curtainMesh;
        private Material moteMaterial;
        private MaterialPropertyBlock block;
        private float strength;
        private float target;

        public static TerritoryRing Build(Transform parent, MarshLayout layout)
        {
            var root = new GameObject("ApexTerritory");
            root.transform.SetParent(parent, false);
            TerritoryRing ring = root.AddComponent<TerritoryRing>();
            ring.Make(layout);
            root.SetActive(false);
            return ring;
        }

        /// <summary>Called every frame with the local Apex Elder's hold (null for anyone else) and whether a rival is crowned.</summary>
        public void Show(ApexTerritory hold, bool rivalCrowned)
        {
            bool crowned = rivalCrowned || (hold != null && hold.IsCrowned);
            target = crowned ? 1f : hold != null ? Mathf.Lerp(0.3f, 0.8f, hold.Claim) : 0f;
            if (target > 0f && !gameObject.activeSelf) gameObject.SetActive(true);
        }

        private void Make(MarshLayout layout)
        {
            block = new MaterialPropertyBlock();
            Vector2 centre = ApexTerritory.CenterOf(layout.PlayableBounds);
            float radius = ApexTerritory.RadiusOf(layout.PlayableBounds);
            transform.position = new Vector3(centre.x, SurfaceAt(layout, centre), centre.y);
            MakeCurtain(radius);

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) return;
            moteMaterial = new Material(shader) { name = "ApexTerritoryMote (runtime)" };
            Mesh ball = LowPolyMesh.Primitive(PrimitiveType.Sphere);
            for (int i = 0; i < Motes; i++)
            {
                float angle = i * Mathf.PI * 2f / Motes;
                Vector2 at = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
                motesAt[i] = new Vector3(at.x, SurfaceAt(layout, at) + MoteHeight, at.y);
                var mote = new GameObject("Mote");
                mote.transform.SetParent(transform, false);
                mote.AddComponent<MeshFilter>().sharedMesh = ball;
                MeshRenderer look = mote.AddComponent<MeshRenderer>();
                look.sharedMaterial = moteMaterial;
                look.shadowCastingMode = ShadowCastingMode.Off;
                look.receiveShadows = false;
                motes[i] = mote.transform;
            }
        }

        private void MakeCurtain(float radius)
        {
            Material material = Resources.Load<Material>(LightShafts.ConeMaterialPath);
            if (material == null || material.shader == null || !material.shader.isSupported) return;
            curtainMesh = LowPolyMesh.ShaftCone(CurtainSides, 0.5f);
            var go = new GameObject("Curtain");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = Vector3.up * (CurtainHeight * 0.5f);
            go.transform.localScale = new Vector3(radius * 2f, CurtainHeight, radius * 2f);
            go.AddComponent<MeshFilter>().sharedMesh = curtainMesh;
            curtain = go.AddComponent<MeshRenderer>();
            curtain.sharedMaterial = material;
            curtain.shadowCastingMode = ShadowCastingMode.Off;
            curtain.receiveShadows = false;
        }

        // The ground, or the water where a pond covers it.
        private static float SurfaceAt(MarshLayout layout, Vector2 point)
        {
            float height = MarshLayoutQueries.GroundAt(layout, point);
            for (int i = 0; i < layout.Ponds.Count; i++)
                if (MarshLayoutQueries.InWater(layout.Ponds[i], point))
                    height = Mathf.Max(height, MarshLayoutQueries.WaterLevel(layout, layout.Ponds[i]));
            return height;
        }

        private void LateUpdate()
        {
            strength = Mathf.MoveTowards(strength, target, FadePerSecond * Time.deltaTime);
            if (strength <= 0f)
            {
                gameObject.SetActive(false);
                return;
            }
            float shimmer = strength * (0.85f + 0.15f * Mathf.Sin(Time.time * 1.6f));
            if (curtain != null)
            {
                Color light = Gold;
                light.a = 0.12f * shimmer;
                block.SetColor(BaseColorId, light);
                curtain.SetPropertyBlock(block);
            }
            if (moteMaterial == null) return;
            moteMaterial.SetColor(BaseColorId, Gold * (0.5f + shimmer));
            for (int i = 0; i < Motes; i++)
            {
                float phase = Time.time * 0.9f + i * 1.7f;
                motes[i].position = motesAt[i] + Vector3.up * (Mathf.Sin(phase) * 0.25f);
                motes[i].localScale = Vector3.one * (MoteSize * strength * (0.75f + 0.25f * Mathf.Sin(phase * 2.3f)));
            }
        }

        private void OnDestroy()
        {
            if (curtainMesh != null) Destroy(curtainMesh);
            if (moteMaterial != null) Destroy(moteMaterial);
        }
    }
}
