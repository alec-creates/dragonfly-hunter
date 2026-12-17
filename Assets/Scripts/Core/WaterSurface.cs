using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Keeps the marsh's water moving: slowly slides the ripple detail map across every water surface, so light
    /// glints drift over the ponds. Works on runtime copies of the water materials, never the assets. The ripple
    /// detail dims with the sun (<see cref="RippleScale"/>), so the ponds don't glow at night.
    /// </summary>
    public class WaterSurface : MonoBehaviour
    {
        private static readonly int DetailMapId = Shader.PropertyToID("_DetailAlbedoMap");
        private static readonly int DetailAlbedoScaleId = Shader.PropertyToID("_DetailAlbedoMapScale");
        private static readonly int DetailNormalScaleId = Shader.PropertyToID("_DetailNormalMapScale");

        [SerializeField] private Renderer[] surfaces = new Renderer[0];
        [Tooltip("How fast the ripples slide, in texture tiles per second.")]
        [SerializeField] private Vector2 rippleDrift = new Vector2(0.012f, 0.007f);
        [Tooltip("How much of the ripple detail is left with no sun at all (night).")]
        [SerializeField, Range(0f, 1f)] private float nightRipple = 0.2f;

        private readonly List<Material> instances = new List<Material>();
        private readonly List<Vector2> detailScales = new List<Vector2>();
        private MarshDayCycle cycle;
        private float dayKeyIntensity = 1f;

        /// <summary>
        /// How much of the ripple detail shows for a key light of <paramref name="keyIntensity"/>, against the full
        /// <paramref name="dayKeyIntensity"/>: all of it in full sun, down to <paramref name="night"/> in the dark.
        /// </summary>
        public static float RippleScale(float keyIntensity, float dayKeyIntensity, float night)
        {
            float sun = dayKeyIntensity > 0f ? Mathf.Clamp01(keyIntensity / dayKeyIntensity) : 1f;
            return Mathf.Lerp(Mathf.Clamp01(night), 1f, sun);
        }

        public void Configure(Renderer[] waterRenderers) => surfaces = waterRenderers;

        private void Awake()
        {
            var copies = new Dictionary<Material, Material>();
            for (int i = 0; i < surfaces.Length; i++)
            {
                Renderer surface = surfaces[i];
                if (surface == null || surface.sharedMaterial == null) continue;
                if (!copies.TryGetValue(surface.sharedMaterial, out Material copy))
                {
                    copy = new Material(surface.sharedMaterial);
                    copies.Add(surface.sharedMaterial, copy);
                    instances.Add(copy);
                    detailScales.Add(new Vector2(
                        copy.HasProperty(DetailAlbedoScaleId) ? copy.GetFloat(DetailAlbedoScaleId) : 0f,
                        copy.HasProperty(DetailNormalScaleId) ? copy.GetFloat(DetailNormalScaleId) : 0f));
                }
                surface.sharedMaterial = copy;
            }
        }

        private void Start()
        {
            cycle = FindAnyObjectByType<MarshDayCycle>();
            MarshPalette palette = MarshPalette.Load();
            if (palette != null && palette.day.keyIntensity > 0f) dayKeyIntensity = palette.day.keyIntensity;
        }

        private void OnDestroy()
        {
            for (int i = 0; i < instances.Count; i++) Destroy(instances[i]);
        }

        private void Update()
        {
            Vector2 offset = rippleDrift * Time.time;
            offset.x = Mathf.Repeat(offset.x, 1f);
            offset.y = Mathf.Repeat(offset.y, 1f);
            float ripple = cycle != null && cycle.KeyLight != null ? RippleScale(cycle.KeyLight.intensity, dayKeyIntensity, nightRipple) : 1f;
            for (int i = 0; i < instances.Count; i++)
            {
                Material m = instances[i];
                m.SetTextureOffset(DetailMapId, offset);
                Vector2 full = detailScales[i];
                if (full.x > 0f) m.SetFloat(DetailAlbedoScaleId, full.x * ripple);
                if (full.y > 0f) m.SetFloat(DetailNormalScaleId, full.y * ripple);
            }
        }
    }
}
