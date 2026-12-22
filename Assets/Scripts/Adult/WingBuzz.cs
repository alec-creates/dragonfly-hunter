using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// The whirr of a dragonfly's wings, made in code so it needs no asset. Another bug's wings are a 3D sound with a
    /// steep falloff (<see cref="WingBuzzTuning.Falloff"/>): heard only close by, through the mixer's Creatures group.
    /// The player's own wings are a faint, flat layer in the Effects group. Pitch and volume follow the bug's speed,
    /// measured from how far it moved, so it works the same for the local player, other players' puppets and NPCs.
    /// Silent while the body is hidden. Add with <see cref="Ensure"/>; the sound sits on its own child object.
    /// </summary>
    public class WingBuzz : MonoBehaviour
    {
        private const int SampleRate = 22050;
        private const float SmoothSeconds = 0.25f;
        private const float VisibilityCheckSeconds = 0.25f;
        // Wings wind up a touch while the eyes lock on.
        private const float FocusPitchRise = 0.07f;

        private static AudioClip clip;
        private static AnimationCurve falloffCurve;

        private AudioSource source;
        private DragonflyController controller;
        private Renderer[] renderers;
        private Vector3 lastPosition;
        private float speed;
        private float pitchJitter = 1f;
        private float focusBlend;
        private float nextVisibilityCheck;
        private bool visible = true;
        private bool own;
        private bool started;

        /// <summary>Adds the buzz to <paramref name="body"/> unless it already has one.</summary>
        public static WingBuzz Ensure(GameObject body)
        {
            if (body == null) return null;
            WingBuzz buzz = body.GetComponent<WingBuzz>();
            return buzz != null ? buzz : body.AddComponent<WingBuzz>();
        }

        /// <summary>True when these are the local player's own wings.</summary>
        public bool IsOwn => own;

        private void Awake()
        {
            controller = GetComponent<DragonflyController>();
            renderers = GetComponentsInChildren<Renderer>(true);
            // A small random offset per bug so a swarm does not buzz in unison.
            pitchJitter = 0.95f + 0.1f * Random.value;

            var go = new GameObject("WingBuzz");
            go.transform.SetParent(transform, false);
            source = go.AddComponent<AudioSource>();
            source.clip = Clip;
            source.loop = true;
            source.playOnAwake = false;
            source.priority = 170;
            source.dopplerLevel = 0.25f;
            source.spread = 30f;
            source.volume = 0f;
            source.rolloffMode = AudioRolloffMode.Custom;
            source.maxDistance = WingBuzzTuning.AudibleRange;
            source.SetCustomCurve(AudioSourceCurveType.CustomRolloff, FalloffCurve);
        }

        private void OnEnable()
        {
            lastPosition = transform.position;
            speed = 0f;
            started = false;
            focusBlend = 0f;
        }

        private void OnDisable()
        {
            if (source != null) source.Stop();
        }

        private void Update()
        {
            if (source == null) return;
            float dt = Time.deltaTime;
            if (dt > 0f)
            {
                float measured = (transform.position - lastPosition).magnitude / dt;
                // A teleport (respawn, a body swap) is not flight: ignore jumps faster than any dart.
                if (measured < WingBuzzTuning.DartSpeed * 3f)
                    speed = Mathf.Lerp(speed, measured, 1f - Mathf.Exp(-dt / SmoothSeconds));
            }
            lastPosition = transform.position;

            if (Time.unscaledTime >= nextVisibilityCheck)
            {
                nextVisibilityCheck = Time.unscaledTime + VisibilityCheckSeconds;
                visible = AnyRendererShowing();
            }

            // The local player's controller only runs on the machine that flies it; puppets and NPCs have it off or none.
            bool isOwn = controller != null && controller.isActiveAndEnabled;
            if (isOwn != own || !started) ApplyRole(isOwn);

            bool audible = visible && !GameSession.GameplayPaused;
            if (!audible)
            {
                if (source.isPlaying) source.Pause();
                return;
            }

            float focusing = own && controller.IsFocusing ? 1f : 0f;
            focusBlend = Mathf.Lerp(focusBlend, focusing, 1f - Mathf.Exp(-dt / SmoothSeconds));
            source.pitch = WingBuzzTuning.Pitch(speed) * pitchJitter * (own ? 0.92f : 1f) * (1f + FocusPitchRise * focusBlend);
            source.volume = WingBuzzTuning.Volume(speed, own);
            if (!source.isPlaying)
            {
                if (source.time <= 0f) source.time = Random.value * source.clip.length;
                source.Play();
            }
        }

        private void ApplyRole(bool isOwn)
        {
            own = isOwn;
            started = true;
            source.spatialBlend = own ? 0f : 1f;
            GameAudio.Route(source, own ? AudioBus.Effects : AudioBus.Creatures);
        }

        private bool AnyRendererShowing()
        {
            if (renderers == null || renderers.Length == 0) return true;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r != null && r.enabled && r.gameObject.activeInHierarchy) return true;
            }
            return false;
        }

        private static AnimationCurve FalloffCurve
        {
            get
            {
                if (falloffCurve != null) return falloffCurve;
                const int Keys = 16;
                var keys = new Keyframe[Keys + 1];
                for (int i = 0; i <= Keys; i++)
                {
                    float t = i / (float)Keys;
                    keys[i] = new Keyframe(t, WingBuzzTuning.Falloff(t * WingBuzzTuning.AudibleRange));
                }
                falloffCurve = new AnimationCurve(keys);
                for (int i = 0; i <= Keys; i++) falloffCurve.SmoothTangents(i, 0f);
                return falloffCurve;
            }
        }

        private static AudioClip Clip => clip != null ? clip : clip = MakeClip();

        /// <summary>
        /// One second of soft, airy whirr: band-limited noise beaten at 30 wingbeats a second, with a faint
        /// second harmonic. Filtered round the loop twice and beaten a whole number of times, so it loops without a seam.
        /// No low drone: that is what made the old mix sound like a helicopter.
        /// </summary>
        private static AudioClip MakeClip()
        {
            int n = SampleRate;
            var rng = new System.Random(7);
            var noise = new float[n];
            for (int i = 0; i < n; i++) noise[i] = (float)(rng.NextDouble() * 2.0 - 1.0);
            float[] high = LoopLowPass(noise, 1800f);
            float[] low = LoopLowPass(noise, 260f);

            const float Beat = 30f;
            var data = new float[n];
            float peak = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)SampleRate;
                float stroke = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * Beat * t);
                float beat = 0.35f + 0.65f * stroke * stroke;
                float tone = 0.12f * Mathf.Sin(2f * Mathf.PI * Beat * 8f * t) * stroke;
                float v = (high[i] - low[i]) * beat + tone;
                data[i] = v;
                peak = Mathf.Max(peak, Mathf.Abs(v));
            }
            float gain = peak > 0f ? 0.6f / peak : 1f;
            for (int i = 0; i < n; i++) data[i] *= gain;

            AudioClip made = AudioClip.Create("WingBuzz", n, 1, SampleRate, false);
            made.SetData(data, 0);
            return made;
        }

        private static float[] LoopLowPass(float[] input, float cutoff)
        {
            float rc = 1f / (2f * Mathf.PI * cutoff);
            float dt = 1f / SampleRate;
            float a = dt / (rc + dt);
            var output = new float[input.Length];
            float y = 0f;
            for (int pass = 0; pass < 2; pass++)
            {
                for (int i = 0; i < input.Length; i++)
                {
                    y += a * (input[i] - y);
                    output[i] = y;
                }
            }
            return output;
        }
    }
}
