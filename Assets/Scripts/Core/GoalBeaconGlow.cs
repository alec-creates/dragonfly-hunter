using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Style B's goal beacon: the better pond's tall marker column becomes a soft faceted shaft of light (the light shaft
    /// cone, Resources/StyleB/LightShaftCone) instead of a solid cyan pillar. Warm sunlight by day, a pale moonbeam at
    /// night (<see cref="MarshPalette.GoalBeaconAt"/>); it fades out at its foot, so it never stands in the pond, and
    /// fades away as the camera comes close, so it reads from across the marsh and not over the water.
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    public sealed class GoalBeaconGlow : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        // Distances from the column's axis over which it fades in, in metres.
        private static readonly Vector2 NearFade = new Vector2(10f, 35f);
        // How tall the shaft stands, in metres: a glow over the reeds, not a pillar into the sky.
        public const float Height = 11f;
        private static Mesh cone;

        private Renderer shaft;
        private MarshDayCycle cycle;
        private MarshPalette palette;
        private MaterialPropertyBlock block;

        /// <summary>
        /// Turns the beacon column <paramref name="column"/> (a primitive cylinder, centred halfway up) into the shaft.
        /// Leaves it alone when the cone material is missing or unsupported. Returns the glow, or null.
        /// </summary>
        public static GoalBeaconGlow Restyle(GameObject column, MarshDayCycle dayCycle, float footRadius)
        {
            if (column == null || !column.TryGetComponent(out MeshFilter filter) || !column.TryGetComponent(out Renderer renderer)) return null;
            if (column.TryGetComponent(out GoalBeaconGlow existing)) return existing;
            Material material = Resources.Load<Material>(LightShafts.ConeMaterialPath);
            if (material == null || material.shader == null || !material.shader.isSupported) return null;
            if (cone == null) cone = LowPolyMesh.ShaftCone(7, 0.1f);
            // The cylinder is centred halfway up; the cone is 1 unit tall from its base, so sit it on the ground.
            Vector3 s = column.transform.localScale;
            float height = Mathf.Min(s.y * 2f, Height);
            column.transform.position -= Vector3.up * (s.y - height * 0.5f);
            column.transform.localScale = new Vector3(footRadius * 2f, height, footRadius * 2f);
            filter.sharedMesh = cone;
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            GoalBeaconGlow glow = column.AddComponent<GoalBeaconGlow>();
            glow.cycle = dayCycle;
            return glow;
        }

        /// <summary>How strongly the beacon shows from <paramref name="axisDistance"/> metres off its axis (0 close, 1 far).</summary>
        public static float DistanceFade(float axisDistance) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(NearFade.x, NearFade.y, axisDistance));

        private void Awake()
        {
            shaft = GetComponent<Renderer>();
            palette = MarshPalette.Load();
            block = new MaterialPropertyBlock();
        }

        private void LateUpdate()
        {
            Camera cam = Camera.main;
            if (cam == null || shaft == null) return;
            float dusk = cycle != null ? cycle.Dusk : 0f;
            Color c = palette.GoalBeaconAt(dusk);
            Vector3 toEye = cam.transform.position - transform.position;
            float axis = new Vector2(toEye.x, toEye.z).magnitude;
            c.a *= DistanceFade(axis);
            shaft.enabled = c.a > 0.002f;
            if (!shaft.enabled) return;
            shaft.GetPropertyBlock(block);
            block.SetColor(BaseColorId, c);
            shaft.SetPropertyBlock(block);
        }
    }
}
