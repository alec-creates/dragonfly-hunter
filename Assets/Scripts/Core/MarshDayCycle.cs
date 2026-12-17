using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// A slow day, sunset and dusk loop for the marsh: moves and tints the one key light (sun by day, a cool moon at
    /// dusk), and blends the ambient light, fog and sky with it. Glows, fireflies, light shafts and ambient audio read
    /// <see cref="Dusk"/> to fade in and out. Online, the networking layer feeds the host's clock in so every player
    /// shares the same time of day.
    /// </summary>
    public class MarshDayCycle : MonoBehaviour
    {
        /// <summary>One time of day: what the light, sky and fog look like at it.</summary>
        [Serializable]
        public struct Look
        {
            public Color keyColor;
            public float keyIntensity;
            [Tooltip("Key light height above the horizon, in degrees.")]
            public float keyElevation;
            [Tooltip("Key light compass direction, in degrees.")]
            public float keyYaw;
            public Color ambientSky;
            public Color ambientEquator;
            public Color ambientGround;
            public Color fogColor;
            public float fogDensity;
            public Color skyTint;
            public float skyExposure;
        }

        private static readonly int SkyTintId = Shader.PropertyToID("_SkyTint");
        private static readonly int ExposureId = Shader.PropertyToID("_Exposure");
        private static readonly int GroundColorId = Shader.PropertyToID("_GroundColor");

        [SerializeField] private Light keyLight;
        [Tooltip("Seconds for one whole loop: day, sunset, dusk, and back.")]
        [SerializeField, Min(10f)] private float cycleSeconds = 540f;
        [Tooltip("Where in the loop a fresh marsh starts: 0 is midday, 0.5 is deepest dusk.")]
        [SerializeField, Range(0f, 1f)] private float startPhase = 0.05f;
        [SerializeField] private Look day;
        [SerializeField] private Look sunset;
        [SerializeField] private Look dusk;
        [Tooltip("Take the key light, ambient and fog colours from Resources/MarshPalette; the sky dome keeps the looks above.")]
        [SerializeField] private bool usePalette = true;

        private Material skyInstance;
        private double sharedClock;
        private int sharedClockFrame = -10;

        /// <summary>0 in full day, 0.5 at sunset, 1 at deepest dusk.</summary>
        public float Dusk { get; private set; }

        /// <summary>Unit vector toward the sun. It follows the key light through the day, then sinks below the horizon.</summary>
        public Vector3 SunDirection { get; private set; } = Vector3.up;

        /// <summary>0 to 1: how much of the sun shows (full by day and at sunset, gone once it has set).</summary>
        public float SunVisibility { get; private set; } = 1f;

        /// <summary>Unit vector toward the moon: where the key light comes from at dusk.</summary>
        public Vector3 MoonDirection { get; private set; } = Vector3.up;

        /// <summary>0 to 1: how much of the moon shows (only as dusk deepens).</summary>
        public float MoonVisibility { get; private set; }

        /// <summary>The key light this cycle drives, if any.</summary>
        public Light KeyLight => keyLight;

        /// <summary>
        /// Look tuning only: 0 to 1 pins the loop at that phase (0 midday, 0.5 deepest dusk); below 0 runs the clock.
        /// </summary>
        public float PhaseOverride { get; set; } = -1f;

        /// <summary>How strongly sunbeams read: full by day and at sunset, gone at dusk.</summary>
        public float SunBeams => 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.55f, 0.85f, Dusk));

        /// <summary>Networking only: this frame's shared clock in seconds, so all players see the same time of day.</summary>
        public void UseSharedClock(double seconds)
        {
            sharedClock = seconds;
            sharedClockFrame = Time.frameCount;
        }

        /// <summary>Takes the light and air of day, sunset and night from <paramref name="palette"/>.</summary>
        public void UsePalette(MarshPalette palette)
        {
            if (palette == null) return;
            day = palette.ToLook(palette.day, day);
            sunset = palette.ToLook(palette.sunset, sunset);
            dusk = palette.ToLook(palette.night, dusk);
            if (keyLight != null) keyLight.shadowStrength = palette.keyShadowStrength;
        }

        /// <summary>The key light, ambient and fog of time of day <paramref name="dusk01"/> (0 day, 0.5 sunset, 1 night).</summary>
        public Look LookAt(float dusk01)
        {
            Look a = dusk01 < 0.5f ? day : sunset;
            Look b = dusk01 < 0.5f ? sunset : dusk;
            float t = dusk01 < 0.5f ? dusk01 * 2f : (dusk01 - 0.5f) * 2f;
            return new Look
            {
                keyColor = Color.Lerp(a.keyColor, b.keyColor, t),
                keyIntensity = Mathf.Lerp(a.keyIntensity, b.keyIntensity, t),
                keyElevation = Mathf.Lerp(a.keyElevation, b.keyElevation, t),
                keyYaw = Mathf.LerpAngle(a.keyYaw, b.keyYaw, t),
                ambientSky = Color.Lerp(a.ambientSky, b.ambientSky, t),
                ambientEquator = Color.Lerp(a.ambientEquator, b.ambientEquator, t),
                ambientGround = Color.Lerp(a.ambientGround, b.ambientGround, t),
                fogColor = Color.Lerp(a.fogColor, b.fogColor, t),
                fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, t),
                skyTint = Color.Lerp(a.skyTint, b.skyTint, t),
                skyExposure = Mathf.Lerp(a.skyExposure, b.skyExposure, t),
            };
        }

        /// <summary>Fills in the three looks with the marsh's default palette.</summary>
        public void SetDefaultLooks()
        {
            day = new Look
            {
                keyColor = new Color(1f, 0.96f, 0.88f), keyIntensity = 1.25f, keyElevation = 52f, keyYaw = -30f,
                ambientSky = new Color(0.56f, 0.64f, 0.70f), ambientEquator = new Color(0.46f, 0.52f, 0.44f),
                ambientGround = new Color(0.24f, 0.24f, 0.18f),
                fogColor = new Color(0.66f, 0.74f, 0.74f), fogDensity = 0.0055f,
                skyTint = new Color(0.52f, 0.60f, 0.66f), skyExposure = 1.15f,
            };
            sunset = new Look
            {
                keyColor = new Color(1f, 0.66f, 0.38f), keyIntensity = 0.95f, keyElevation = 11f, keyYaw = -62f,
                ambientSky = new Color(0.52f, 0.46f, 0.52f), ambientEquator = new Color(0.50f, 0.38f, 0.30f),
                ambientGround = new Color(0.20f, 0.16f, 0.12f),
                fogColor = new Color(0.74f, 0.58f, 0.46f), fogDensity = 0.0068f,
                skyTint = new Color(0.62f, 0.46f, 0.40f), skyExposure = 0.85f,
            };
            dusk = new Look
            {
                keyColor = new Color(0.56f, 0.66f, 0.95f), keyIntensity = 0.32f, keyElevation = 38f, keyYaw = 150f,
                ambientSky = new Color(0.18f, 0.22f, 0.34f), ambientEquator = new Color(0.13f, 0.16f, 0.20f),
                ambientGround = new Color(0.06f, 0.07f, 0.07f),
                fogColor = new Color(0.16f, 0.20f, 0.28f), fogDensity = 0.0075f,
                skyTint = new Color(0.30f, 0.34f, 0.52f), skyExposure = 0.22f,
            };
        }

        private void Awake()
        {
            if (usePalette) UsePalette(MarshPalette.Load());
            // Work on a copy of the sky so play mode never edits the material asset.
            if (RenderSettings.skybox != null)
            {
                skyInstance = new Material(RenderSettings.skybox);
                RenderSettings.skybox = skyInstance;
            }
            if (keyLight != null) RenderSettings.sun = keyLight;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Exponential;
            Apply();
        }

        private void OnDestroy()
        {
            if (skyInstance != null) Destroy(skyInstance);
        }

        private void Update() => Apply();

        private void Apply()
        {
            double clock = Time.frameCount - sharedClockFrame <= 1 ? sharedClock : Time.timeSinceLevelLoad;
            float phase = PhaseOverride >= 0f
                ? Mathf.Repeat(PhaseOverride, 1f)
                : Mathf.Repeat((float)(clock / cycleSeconds) + startPhase, 1f);
            // Cosine loop flattened at both ends, so full day and full dusk each hold for a while.
            float raw = 0.5f - 0.5f * Mathf.Cos(phase * Mathf.PI * 2f);
            Dusk = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.12f, 0.88f, raw));

            Look a = Dusk < 0.5f ? day : sunset;
            Look b = Dusk < 0.5f ? sunset : dusk;
            float t = Dusk < 0.5f ? Dusk * 2f : (Dusk - 0.5f) * 2f;

            if (keyLight != null)
            {
                keyLight.color = Color.Lerp(a.keyColor, b.keyColor, t);
                keyLight.intensity = Mathf.Lerp(a.keyIntensity, b.keyIntensity, t);
                keyLight.transform.rotation = Quaternion.Euler(
                    Mathf.Lerp(a.keyElevation, b.keyElevation, t), Mathf.LerpAngle(a.keyYaw, b.keyYaw, t), 0f);
            }
            UpdateSunAndMoon();
            RenderSettings.ambientSkyColor = Color.Lerp(a.ambientSky, b.ambientSky, t);
            RenderSettings.ambientEquatorColor = Color.Lerp(a.ambientEquator, b.ambientEquator, t);
            RenderSettings.ambientGroundColor = Color.Lerp(a.ambientGround, b.ambientGround, t);
            Color fog = Color.Lerp(a.fogColor, b.fogColor, t);
            RenderSettings.fogColor = fog;
            RenderSettings.fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, t);

            if (skyInstance == null) return;
            skyInstance.SetColor(SkyTintId, Color.Lerp(a.skyTint, b.skyTint, t));
            skyInstance.SetFloat(ExposureId, Mathf.Lerp(a.skyExposure, b.skyExposure, t));
            // The sky below the horizon matches the fog, so the far edge of the world melts into it.
            skyInstance.SetColor(GroundColorId, fog);
        }

        // By day and at sunset the sun is where the key light comes from. Past sunset it keeps its sunset bearing and
        // sinks below the horizon while the light swings round to the moon, which only shows once it is in place.
        private void UpdateSunAndMoon()
        {
            if (Dusk <= 0.5f)
            {
                float t = Dusk * 2f;
                SunDirection = Toward(Mathf.Lerp(day.keyElevation, sunset.keyElevation, t), Mathf.LerpAngle(day.keyYaw, sunset.keyYaw, t));
                SunVisibility = 1f;
            }
            else
            {
                float sink = Mathf.Clamp01((Dusk - 0.5f) * 5f);
                SunDirection = Toward(Mathf.Lerp(sunset.keyElevation, -12f, sink), sunset.keyYaw);
                SunVisibility = 1f - Mathf.SmoothStep(0f, 1f, sink);
            }
            MoonDirection = Toward(dusk.keyElevation, dusk.keyYaw);
            MoonVisibility = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.72f, 0.94f, Dusk));
        }

        private static Vector3 Toward(float elevation, float yaw) => -(Quaternion.Euler(elevation, yaw, 0f) * Vector3.forward);
    }
}
