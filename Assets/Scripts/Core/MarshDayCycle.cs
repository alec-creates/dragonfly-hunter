using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The marsh's time of day: moves and tints the one key light (sun by day, a cool moon at night), and blends the
    /// ambient light, fog and sky with it. Glows, fireflies, light shafts and ambient audio read <see cref="Dusk"/> to fade
    /// in and out. The day is a slow loop (<see cref="MarshDayLoop"/>), and in the marsh (a scene with a
    /// <see cref="LiveMarsh"/>) birds hunt a little harder in the dark half of it. With
    /// <see cref="MarshRunClock.ExtractionRunEnabled"/> on, the marsh's clock is one way instead: Dawn, Midday, Dusk, then
    /// Night, which holds and closes in with thicker fog and darker light (<see cref="MarshRunClock"/>). Online, the networking layer feeds the host's clock in so every player shares the
    /// same time of day.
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

        /// <summary>Which clock drives the light.</summary>
        public enum ClockMode : byte
        {
            /// <summary>Marsh rules in a scene with a <see cref="LiveMarsh"/>, the plain loop anywhere else.</summary>
            Auto,
            /// <summary>Day, sunset, dusk and back, forever.</summary>
            Loop,
            /// <summary>Marsh rules in any scene: Dawn, Midday, Dusk, Night, and Night holds, while extraction runs are on.</summary>
            OneWayRun,
        }

        private static readonly int SkyTintId = Shader.PropertyToID("_SkyTint");
        private static readonly int ExposureId = Shader.PropertyToID("_Exposure");
        private static readonly int GroundColorId = Shader.PropertyToID("_GroundColor");

        [SerializeField] private Light keyLight;
        [Tooltip("Loop only: seconds for one whole loop: day, sunset, dusk, and back.")]
        [SerializeField, Min(10f)] private float cycleSeconds = 540f;
        [Tooltip("Loop only: where in the loop a fresh marsh starts: 0 is midday, 0.5 is deepest dusk.")]
        [SerializeField, Range(0f, 1f)] private float startPhase = 0.05f;
        [Tooltip("Auto plays by the marsh's rules in the live marsh (the one-way clock only while extraction runs are on) and is the plain loop anywhere else.")]
        [SerializeField] private ClockMode clockMode = ClockMode.Auto;
        [Tooltip("One-way run only: seconds from Dawn to full Night. Every phase scales with it (15 minutes = Dusk at 10, Night at 14).")]
        [SerializeField, Min(MarshRunClock.MinRunSeconds)] private float runSeconds = MarshRunClock.DefaultRunSeconds;
        [Tooltip("One-way run only: how much thicker the fog gets as Dusk turns to Night (1 = twice as thick).")]
        [SerializeField, Min(0f)] private float nightFogBoost = 1f;
        [Tooltip("One-way run only: share of the key and ambient light taken away as Dusk turns to Night.")]
        [SerializeField, Range(0f, 0.9f)] private float nightDarken = 0.4f;
        [SerializeField] private Look day;
        [SerializeField] private Look sunset;
        [SerializeField] private Look dusk;
        [Tooltip("Take the key light, ambient and fog colours from Resources/MarshPalette; the sky dome keeps the looks above.")]
        [SerializeField] private bool usePalette = true;

        private Material skyInstance;
        private double sharedClock;
        private int sharedClockFrame = -10;
        private MarshRunClock runClock;
        private bool isMarsh;
        private float gloom;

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

        /// <summary>True while the one-way run clock drives the light (the live marsh with extraction runs on); false for the loop.</summary>
        public bool IsRunClock => isMarsh && MarshRunClock.ExtractionRunEnabled;

        /// <summary>The run's phase timings. Read <see cref="IsRunClock"/> first: a looping cycle still has one, unused.</summary>
        public MarshRunClock RunClock => runClock ??= new MarshRunClock(runSeconds);

        /// <summary>Seconds into the run on this machine: the shared host clock online, plus <see cref="RunClockOffset"/>.</summary>
        public double RunElapsed { get; private set; }

        /// <summary>Where the run is: Dawn, Midday, Dusk or Night. Always Midday on a looping cycle.</summary>
        public RunPhase Phase => IsRunClock ? RunClock.PhaseAt(RunElapsed) : RunPhase.Midday;

        /// <summary>0 at Dawn to 1 at the end of the run.</summary>
        public float RunProgress => IsRunClock ? RunClock.Progress(RunElapsed) : 0f;

        /// <summary>Seconds left until Dusk (0 once it has begun, or on a looping cycle).</summary>
        public float SecondsUntilDusk => IsRunClock ? RunClock.SecondsUntilDusk(RunElapsed) : 0f;

        /// <summary>Seconds left until Night (0 once it has fallen, or on a looping cycle).</summary>
        public float SecondsUntilNight => IsRunClock ? RunClock.SecondsUntilNight(RunElapsed) : 0f;

        /// <summary>0 before Night, 1 once Night is at its worst (the end of the run).</summary>
        public float NightIntensity => IsRunClock ? RunClock.NightIntensity(RunElapsed) : 0f;

        /// <summary>
        /// How hard birds hunt right now: by the light in the marsh (<see cref="NightThreatRules.LevelInLight"/>), by the run's
        /// clock in an extraction run (<see cref="NightThreatRules.Level"/>), and 0 outside the marsh.
        /// </summary>
        public float ThreatLevel => IsRunClock ? NightThreatRules.Level(RunClock, RunElapsed)
            : isMarsh ? NightThreatRules.LevelInLight(Dusk) : 0f;

        /// <summary>
        /// Play-mode testing: seconds the run length is set to; changing it rescales every phase straight away, so a short
        /// value shows a whole run in a minute or two.
        /// </summary>
        public float RunSeconds
        {
            get => RunClock.RunSeconds;
            set
            {
                runSeconds = Mathf.Max(MarshRunClock.MinRunSeconds, value);
                runClock = new MarshRunClock(runSeconds);
            }
        }

        /// <summary>
        /// Play-mode testing: seconds added to this machine's run clock to jump ahead (for example to just before Dusk).
        /// Not shared online: each machine that wants to skip sets its own.
        /// </summary>
        public double RunClockOffset { get; set; }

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
            isMarsh = clockMode == ClockMode.OneWayRun
                || (clockMode == ClockMode.Auto && FindAnyObjectByType<LiveMarsh>(FindObjectsInactive.Include) != null);
            runClock = new MarshRunClock(runSeconds);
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
            gloom = 0f;
            bool oneWay = IsRunClock;
            if (oneWay) RunElapsed = System.Math.Max(0.0, clock + RunClockOffset);
            if (oneWay && PhaseOverride < 0f)
            {
                Dusk = RunClock.LookAt(RunElapsed);
                gloom = RunClock.Gloom(RunElapsed);
            }
            else
            {
                Dusk = MarshDayLoop.LookAt(PhaseOverride >= 0f
                    ? Mathf.Repeat(PhaseOverride, 1f)
                    : MarshDayLoop.PhaseAt(clock, cycleSeconds, startPhase));
            }
            // As Dusk turns to Night in a run, the light drains and the fog closes in beyond the plain night look.
            float lightLeft = 1f - nightDarken * gloom;

            Look a = Dusk < 0.5f ? day : sunset;
            Look b = Dusk < 0.5f ? sunset : dusk;
            float t = Dusk < 0.5f ? Dusk * 2f : (Dusk - 0.5f) * 2f;

            if (keyLight != null)
            {
                keyLight.color = Color.Lerp(a.keyColor, b.keyColor, t);
                keyLight.intensity = Mathf.Lerp(a.keyIntensity, b.keyIntensity, t) * lightLeft;
                keyLight.transform.rotation = Quaternion.Euler(
                    Mathf.Lerp(a.keyElevation, b.keyElevation, t), Mathf.LerpAngle(a.keyYaw, b.keyYaw, t), 0f);
            }
            UpdateSunAndMoon();
            RenderSettings.ambientSkyColor = Color.Lerp(a.ambientSky, b.ambientSky, t) * lightLeft;
            RenderSettings.ambientEquatorColor = Color.Lerp(a.ambientEquator, b.ambientEquator, t) * lightLeft;
            RenderSettings.ambientGroundColor = Color.Lerp(a.ambientGround, b.ambientGround, t) * lightLeft;
            Color fog = Color.Lerp(a.fogColor, b.fogColor, t) * Mathf.Lerp(1f, lightLeft, 0.5f);
            fog.a = 1f;
            RenderSettings.fogColor = fog;
            RenderSettings.fogDensity = Mathf.Lerp(a.fogDensity, b.fogDensity, t) * (1f + nightFogBoost * gloom);

            if (skyInstance == null) return;
            skyInstance.SetColor(SkyTintId, Color.Lerp(a.skyTint, b.skyTint, t));
            skyInstance.SetFloat(ExposureId, Mathf.Lerp(a.skyExposure, b.skyExposure, t) * lightLeft);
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
