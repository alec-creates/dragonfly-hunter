using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Feeds the style B haze pass (DragonflyHunter/MarshHaze) every frame: the palette's haze, tinted by the time of
    /// day from the <see cref="MarshDayCycle"/>, glowing toward its key light, and a murk instead when the camera is
    /// below <see cref="UnderwaterBelow"/> (the nymph's pond). Switching it off clears the haze, so scenes without a
    /// marsh draw untouched.
    /// </summary>
    public sealed class MarshHaze : MonoBehaviour
    {
        /// <summary>The camera counts as under water below this height (the nymph pond lies far under the marsh floor).</summary>
        public const float UnderwaterBelow = -2f;
        // Sky pixels get the haze of this many metres of air, so the horizon melts into it.
        private const float SkyDistance = 160f;
        // Seconds to cross between air and water haze.
        private const float WaterBlendSeconds = 0.4f;

        private static readonly int ParamsId = Shader.PropertyToID("_DH_HazeParams");
        private static readonly int ColorId = Shader.PropertyToID("_DH_HazeColor");
        private static readonly int GlowId = Shader.PropertyToID("_DH_HazeGlow");
        private static readonly int LightDirId = Shader.PropertyToID("_DH_HazeLightDir");
        private static readonly int WaterId = Shader.PropertyToID("_DH_HazeWater");
        private static readonly int WaterColorId = Shader.PropertyToID("_DH_HazeWaterColor");

        private MarshDayCycle cycle;
        private MarshPalette palette;
        private float baseHeight;
        private float water;

        /// <summary>0 with the camera in the air, 1 under the water, blended over <see cref="WaterBlendSeconds"/>.</summary>
        public float Water => water;

        /// <summary>Haze for a marsh lit by <paramref name="dayCycle"/>, settling on ground at <paramref name="groundHeight"/>.</summary>
        public void Configure(MarshDayCycle dayCycle, MarshPalette colours, float groundHeight)
        {
            cycle = dayCycle;
            palette = colours;
            baseHeight = groundHeight;
        }

        private void OnDisable() => Clear();

        /// <summary>No haze: the pass draws nothing visible.</summary>
        public static void Clear()
        {
            Shader.SetGlobalVector(ParamsId, Vector4.zero);
            Shader.SetGlobalVector(WaterId, Vector4.zero);
        }

        private void LateUpdate()
        {
            if (palette == null) palette = MarshPalette.Load();
            Camera cam = Camera.main;
            bool below = cam != null && cam.transform.position.y < UnderwaterBelow;
            water = Mathf.MoveTowards(water, below ? 1f : 0f, Time.deltaTime / WaterBlendSeconds);

            float dusk = cycle != null ? cycle.Dusk : 0f;
            // The palette's fog, not RenderSettings': the sky pulls that toward its blue horizon, and the haze stays warm.
            Color fog = palette.HazeColorAt(dusk);
            Vector3 toLight = Vector3.up;
            Color glow = palette.HazeGlowAt(dusk);
            if (cycle != null && cycle.KeyLight != null)
            {
                toLight = -cycle.KeyLight.transform.forward;
                glow *= cycle.KeyLight.color.maxColorComponent > 0f ? Mathf.Clamp(cycle.KeyLight.intensity, 0.3f, 1.5f) : 0.3f;
            }

            Shader.SetGlobalVector(ParamsId, new Vector4(palette.hazeDensity, palette.hazeFalloff, baseHeight, palette.hazeMax));
            Shader.SetGlobalColor(ColorId, fog);
            Shader.SetGlobalColor(GlowId, Color.Lerp(fog, glow, palette.hazeScatter));
            Shader.SetGlobalVector(LightDirId, toLight);
            Shader.SetGlobalVector(WaterId, new Vector4(water, palette.underwaterFogDensity, SkyDistance, 0f));
            Shader.SetGlobalColor(WaterColorId, palette.underwaterFog);
        }
    }
}
