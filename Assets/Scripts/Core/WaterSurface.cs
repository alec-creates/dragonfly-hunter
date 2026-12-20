using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Calms the marsh's water as the light drains: the MarshWater shader scrolls its own two ripple layers, and this
    /// sets their strength (<c>_RippleStrength</c>) from the key light every frame (<see cref="RippleScale"/>), so the
    /// ponds shimmer in full sun and only faintly under the moon. Works on runtime copies of the water materials,
    /// never the assets.
    /// </summary>
    public class WaterSurface : MonoBehaviour
    {
        private static readonly int RippleStrengthId = Shader.PropertyToID("_RippleStrength");

        [SerializeField] private Renderer[] surfaces = new Renderer[0];
        [Tooltip("How much of the ripple detail is left with no sun at all (night).")]
        [SerializeField, Range(0f, 1f)] private float nightRipple = 0.2f;

        private readonly List<Material> instances = new List<Material>();
        private readonly List<float> fullStrength = new List<float>();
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
                    fullStrength.Add(copy.HasProperty(RippleStrengthId) ? copy.GetFloat(RippleStrengthId) : 0f);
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
            float ripple = cycle != null && cycle.KeyLight != null ? RippleScale(cycle.KeyLight.intensity, dayKeyIntensity, nightRipple) : 1f;
            for (int i = 0; i < instances.Count; i++)
            {
                if (fullStrength[i] > 0f) instances[i].SetFloat(RippleStrengthId, fullStrength[i] * ripple);
            }
        }
    }
}
