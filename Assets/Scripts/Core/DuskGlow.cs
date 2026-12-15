using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Bioluminescence that comes up as the light goes: brightens the emission of its renderers and fades in a few
    /// small point lights with <see cref="MarshDayCycle.Dusk"/>. By day the glow is faint and the lights are off.
    /// </summary>
    public class DuskGlow : MonoBehaviour
    {
        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

        [SerializeField] private MarshDayCycle cycle;
        [SerializeField] private Renderer[] glowRenderers = new Renderer[0];
        [SerializeField] private Light[] glowLights = new Light[0];
        [Tooltip("Share of the full glow left in broad daylight.")]
        [SerializeField, Range(0f, 1f)] private float dayGlow = 0.15f;
        [Tooltip("Point light intensity at deepest dusk.")]
        [SerializeField] private float lightIntensity = 1.2f;

        private Material[] materials;
        private Color[] baseEmission;
        private float lastLevel = -1f;

        public void Configure(MarshDayCycle dayCycle, Renderer[] renderers, Light[] lights)
        {
            cycle = dayCycle;
            glowRenderers = renderers;
            glowLights = lights;
        }

        private void Awake()
        {
            // renderer.material makes a per-renderer copy, so play mode never edits the material asset.
            materials = new Material[glowRenderers.Length];
            baseEmission = new Color[glowRenderers.Length];
            for (int i = 0; i < glowRenderers.Length; i++)
            {
                if (glowRenderers[i] == null) continue;
                materials[i] = glowRenderers[i].material;
                baseEmission[i] = materials[i].GetColor(EmissionId);
            }
        }

        private void OnDestroy()
        {
            if (materials == null) return;
            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] != null) Destroy(materials[i]);
            }
        }

        private void Update()
        {
            float dusk = cycle != null ? cycle.Dusk : 1f;
            float level = Mathf.Lerp(dayGlow, 1f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 0.9f, dusk)));
            if (Mathf.Abs(level - lastLevel) < 0.004f) return;
            lastLevel = level;

            for (int i = 0; i < materials.Length; i++)
            {
                if (materials[i] != null) materials[i].SetColor(EmissionId, baseEmission[i] * level);
            }
            float lightLevel = Mathf.InverseLerp(dayGlow, 1f, level) * lightIntensity;
            for (int i = 0; i < glowLights.Length; i++)
            {
                if (glowLights[i] == null) continue;
                glowLights[i].intensity = lightLevel;
                glowLights[i].enabled = lightLevel > 0.02f;
            }
        }
    }
}
