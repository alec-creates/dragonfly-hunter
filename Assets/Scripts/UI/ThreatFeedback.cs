using System;
using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.Nymph;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// Turns predator pressure and starvation into screen feel: a pulsing edge, camera rumble,
    /// and short punches on locks, dives, shield hits, strikes, and catches.
    ///
    /// Sustained danger is whatever the fish, bird, and hunger components already publish.
    /// One-shot moments come from <see cref="RunState.Feedback"/>. This listens; it is not a singleton.
    ///
    /// A URP Volume, when one is here, drives vignette, color, and chromatic aberration (hunger
    /// desaturates through color adjustments). An IMGUI edge drawn from a texture built once
    /// still darkens the frame if that volume is missing or post-processing is off.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class ThreatFeedback : MonoBehaviour
    {
        [Header("Sources")]
        [Tooltip("Global volume to drive. Created at play time when empty, so greybox scenes still grade.")]
        [SerializeField] private Volume volume;
        [SerializeField] private TopDownCamera topDownCamera;
        [SerializeField] private ChaseCamera chaseCamera;

        [Header("Aggro")]
        [SerializeField] private Color aggroTint = new Color(0.62f, 0.05f, 0.05f, 1f);
        [Tooltip("How hard the edge already is at full predator threat, before the pulse.")]
        [SerializeField] private float aggroEdge = 0.72f;
        [Tooltip("Fraction of the edge that brightens and dims. The pulse speeds up as threat rises.")]
        [SerializeField] private float pulseDepth = 0.38f;
        [SerializeField] private float pulseSpeedMin = 0.85f;
        [SerializeField] private float pulseSpeedMax = 3.6f;
        [Tooltip("Seconds to ease in when a predator gains sight.")]
        [SerializeField] private float aggroRiseTime = 0.08f;
        [Tooltip("Seconds to ease out after line of sight breaks or the nymph hides.")]
        [SerializeField] private float reliefFadeTime = 0.42f;

        [Header("Hunger")]
        [Tooltip("Food fraction where the edge starts to close in. 0.25 matches the hunger bar turning red.")]
        [SerializeField] private float hungerDangerThreshold = 0.25f;
        [SerializeField] private Color hungerTint = new Color(0.02f, 0.025f, 0.03f, 1f);
        [SerializeField] private float hungerEdge = 0.58f;
        [SerializeField] private float hungerRiseTime = 0.85f;
        [Tooltip("How far saturation falls at empty (0 to 100). Volume only; the edge fallback cannot desaturate.")]
        [SerializeField] private float hungerDesaturation = 62f;

        [Header("Camera")]
        [SerializeField] private float nymphRumbleAmplitude = 0.4f;
        [SerializeField] private float adultRumbleAmplitude = 0.07f;
        [SerializeField] private float rumbleFrequencyMin = 1.15f;
        [SerializeField] private float rumbleFrequencyMax = 3.8f;
        [SerializeField] private float lockFovKick = 3.5f;
        [SerializeField] private float diveFovKick = 7.5f;
        [SerializeField] private float lockPitchKick = -1.2f;
        [SerializeField] private float divePitchKick = -3.2f;

        [Header("Impacts")]
        [SerializeField] private float lockFlash = 0.55f;
        [SerializeField] private float diveFlash = 0.92f;
        [SerializeField] private float shieldFlash = 0.78f;
        [SerializeField] private float strikeFlash = 0.36f;
        [SerializeField] private float preyCatchFlash = 0.44f;
        [SerializeField] private float flyCatchFlash = 0.42f;
        [Tooltip("How fast impact flashes fade, in alpha per unscaled second.")]
        [SerializeField] private float flashDecay = 3.4f;
        [SerializeField] private Color aggroFlashColor = new Color(0.9f, 0.12f, 0.08f, 1f);
        [SerializeField] private Color shieldFlashColor = new Color(0.75f, 0.95f, 1f, 1f);
        [SerializeField] private Color strikeFlashColor = new Color(1f, 0.96f, 0.9f, 1f);
        [SerializeField] private Color catchFlashColor = new Color(1f, 0.88f, 0.45f, 1f);
        [Tooltip("Share of an impact flash that washes the whole frame, on top of the edge.")]
        [SerializeField] private float fullScreenFlash = 0.14f;
        [SerializeField] private float nymphShieldPunch = 0.55f;
        [SerializeField] private float nymphStrikePunch = 0.24f;
        [SerializeField] private float nymphCatchPunch = 0.32f;
        [SerializeField] private float adultLockPunch = 0.04f;
        [SerializeField] private float adultDivePunch = 0.1f;
        [SerializeField] private float adultShieldPunch = 0.13f;
        [SerializeField] private float adultCatchPunch = 0.05f;
        [SerializeField] private float shieldFovKick = 2.4f;
        [SerializeField] private float shieldPitchKick = -1.5f;
        [SerializeField] private float catchFovKick = 1.7f;
        [SerializeField] private float catchPitchKick = -0.7f;

        [Header("Volume")]
        [SerializeField] private float vignetteAggro = 0.4f;
        [SerializeField] private float vignetteHunger = 0.34f;
        [SerializeField] private float vignetteSmoothness = 0.52f;
        [SerializeField] private float maxChromatic = 0.32f;
        [SerializeField] private float flashChromatic = 0.5f;
        [SerializeField] private float maxExposureDrop = 0.42f;
        [SerializeField] private Color aggroFilter = new Color(1f, 0.64f, 0.58f, 1f);
        [SerializeField] private Color hungerFilter = new Color(0.62f, 0.66f, 0.7f, 1f);

        private const int EdgeTextureSize = 128;

        private RunState run;
        private bool subscribed;
        private FishPredator[] fish = Array.Empty<FishPredator>();
        private BirdPredator[] birds = Array.Empty<BirdPredator>();
        private DragonflyHunger hunger;

        private Vignette vignette;
        private ColorAdjustments colorAdjustments;
        private ChromaticAberration chromaticAberration;
        private bool volumeBound;
        private Texture2D edgeTex;

        private float fishSmoothed;
        private float birdSmoothed;
        private float hungerSmoothed;
        private float fishVelocity;
        private float birdVelocity;
        private float hungerVelocity;
        private float pulsePhase = Mathf.PI * 0.5f;
        private float flashAlpha;
        private Color flashColor = Color.white;
        private bool settled;
        private float birdRefreshTimer;

        /// <summary>
        /// Old scenes predate this component. Adding it on load keeps the feel working before a rebuild
        /// wires the serialized references. A scene that already has one is left alone.
        /// </summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void EnsurePresent()
        {
            if (FindAnyObjectByType<ThreatFeedback>() != null) return;
            if (FindAnyObjectByType<RunState>() == null) return;
            var go = new GameObject("ThreatFeedback");
            go.AddComponent<ThreatFeedback>();
        }

        private void Awake()
        {
            // The load hook can add a second copy if a scene already has one. Keep the scene copy:
            // destroying the extra here would otherwise stack two vignettes.
            ThreatFeedback[] found = FindObjectsByType<ThreatFeedback>();
            if (found.Length > 1 && gameObject.name == "ThreatFeedback")
            {
                // Destroy is end-of-frame. Disable now so this copy does not subscribe or draw before then.
                enabled = false;
                Destroy(gameObject);
                return;
            }

            Subscribe();
            if (topDownCamera == null) topDownCamera = FindAnyObjectByType<TopDownCamera>();
            if (chaseCamera == null) chaseCamera = FindAnyObjectByType<ChaseCamera>();
            fish = FindObjectsByType<FishPredator>();
            birds = FindObjectsByType<BirdPredator>();
            if (hunger == null) hunger = FindAnyObjectByType<DragonflyHunger>(FindObjectsInactive.Include);
            CreateEdgeTexture();
            EnsureVolume();
            EnablePostProcessing();
        }

        /// <summary>Reads hunger from this dragonfly. Called again when a network player takes over.</summary>
        public void BindDragonfly(DragonflyController dragonfly)
        {
            hunger = dragonfly != null ? dragonfly.GetComponent<DragonflyHunger>() : null;
        }

        private void OnDestroy()
        {
            if (subscribed && run != null)
            {
                run.Feedback -= OnBeat;
                run.SetThreatIntensity(0f);
            }
            if (edgeTex != null) Destroy(edgeTex);
        }

        private void Update()
        {
            Subscribe();
            RefreshBirds();

            float fishTarget = MaxThreat(fish);
            float birdTarget = MaxThreat(birds);
            float hungerTarget = HungerThreat();
            bool live = fishTarget > 0.001f || birdTarget > 0.001f || hungerTarget > 0.001f
                        || fishSmoothed > 0.001f || birdSmoothed > 0.001f || hungerSmoothed > 0.001f
                        || flashAlpha > 0.001f;
            if (!live && settled) return;

            fishSmoothed = Smooth(fishSmoothed, ref fishVelocity, fishTarget, fishTarget > fishSmoothed ? aggroRiseTime : reliefFadeTime);
            birdSmoothed = Smooth(birdSmoothed, ref birdVelocity, birdTarget, birdTarget > birdSmoothed ? aggroRiseTime : reliefFadeTime);
            hungerSmoothed = Smooth(hungerSmoothed, ref hungerVelocity, hungerTarget, hungerTarget > hungerSmoothed ? hungerRiseTime : reliefFadeTime);
            // SmoothDamp never quite arrives. Snap the tail so a broken chase leaves no residual grade.
            if (fishTarget <= 0f && fishSmoothed < 0.01f) { fishSmoothed = 0f; fishVelocity = 0f; }
            if (birdTarget <= 0f && birdSmoothed < 0.01f) { birdSmoothed = 0f; birdVelocity = 0f; }
            if (hungerTarget <= 0f && hungerSmoothed < 0.01f) { hungerSmoothed = 0f; hungerVelocity = 0f; }

            float predator = Mathf.Max(fishSmoothed, birdSmoothed);
            if (predator > 0.01f)
                pulsePhase += Time.deltaTime * Mathf.Lerp(pulseSpeedMin, pulseSpeedMax, predator);

            flashAlpha = Mathf.MoveTowards(flashAlpha, 0f, flashDecay * Time.unscaledDeltaTime);

            PushRumble(fishSmoothed, birdSmoothed);
            ApplyVolume(predator, hungerSmoothed);
            PublishIntensity(Mathf.Max(predator, hungerSmoothed));
            settled = !live;
        }

        private void OnGUI()
        {
            if (edgeTex == null) return;
            if (fishSmoothed <= 0f && birdSmoothed <= 0f && hungerSmoothed <= 0f && flashAlpha <= 0.004f) return;

            float predator = Mathf.Max(fishSmoothed, birdSmoothed);
            float wave = 0.5f + 0.5f * Mathf.Sin(pulsePhase);
            float pulse = 1f - pulseDepth * (1f - wave);
            float edgeAlpha = predator * pulse * aggroEdge + hungerSmoothed * hungerEdge;
            if (edgeAlpha <= 0.004f && flashAlpha <= 0.004f) return;

            int previousDepth = GUI.depth;
            Color previous = GUI.color;
            GUI.depth = 40;

            if (edgeAlpha > 0.004f)
            {
                Color tint = Color.Lerp(hungerTint, aggroTint, Mathf.Clamp01(predator * 2f));
                GUI.color = new Color(tint.r, tint.g, tint.b, Mathf.Clamp01(edgeAlpha));
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), edgeTex, ScaleMode.StretchToFill);
            }

            if (flashAlpha > 0.004f)
            {
                GUI.color = new Color(flashColor.r, flashColor.g, flashColor.b, Mathf.Clamp01(flashAlpha));
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), edgeTex, ScaleMode.StretchToFill);
                GUI.color = new Color(flashColor.r, flashColor.g, flashColor.b, Mathf.Clamp01(flashAlpha * fullScreenFlash));
                GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
            }

            GUI.color = previous;
            GUI.depth = previousDepth;
        }

        private void OnBeat(ThreatBeat beat)
        {
            switch (beat)
            {
                case ThreatBeat.PredatorLock:
                    Spike(lockFlash, aggroFlashColor);
                    KickAdult(lockFovKick, lockPitchKick, adultLockPunch);
                    break;
                case ThreatBeat.PredatorDive:
                    Spike(diveFlash, aggroFlashColor);
                    KickAdult(diveFovKick, divePitchKick, adultDivePunch);
                    break;
                case ThreatBeat.ShieldAbsorb:
                    Spike(shieldFlash, shieldFlashColor);
                    if (topDownCamera != null) topDownCamera.Punch(nymphShieldPunch);
                    KickAdult(shieldFovKick, shieldPitchKick, adultShieldPunch);
                    break;
                case ThreatBeat.JawStrike:
                    Spike(strikeFlash, strikeFlashColor);
                    if (topDownCamera != null) topDownCamera.Punch(nymphStrikePunch);
                    break;
                case ThreatBeat.PreyCatch:
                    Spike(preyCatchFlash, catchFlashColor);
                    if (topDownCamera != null) topDownCamera.Punch(nymphCatchPunch);
                    break;
                case ThreatBeat.FlyCatch:
                    Spike(flyCatchFlash, catchFlashColor);
                    KickAdult(catchFovKick, catchPitchKick, adultCatchPunch);
                    break;
                case ThreatBeat.HuskBurst:
                    // Stronger than a plain shield absorb, and raised just after it, so this punch wins the frame.
                    Spike(Mathf.Min(1f, shieldFlash + 0.14f), shieldFlashColor);
                    if (topDownCamera != null) topDownCamera.Punch(nymphShieldPunch * 1.35f);
                    KickAdult(shieldFovKick * 1.25f, shieldPitchKick, adultShieldPunch * 1.4f);
                    break;
                case ThreatBeat.ReedAmbush:
                    Spike(preyCatchFlash + 0.18f, catchFlashColor);
                    if (topDownCamera != null) topDownCamera.Punch(nymphCatchPunch * 1.3f);
                    break;
                case ThreatBeat.ClutchHeat:
                    Spike(lockFlash, aggroFlashColor);
                    KickAdult(lockFovKick, lockPitchKick, adultLockPunch);
                    break;
                case ThreatBeat.GeneDiscovered:
                    // Raised from the catch, before FlyCatch follows on an adult. Louder so the gold flash wins that step.
                    Spike(0.92f, new Color(1f, 0.78f, 0.22f, 1f));
                    if (topDownCamera != null) topDownCamera.Punch(nymphCatchPunch * 1.25f);
                    KickAdult(catchFovKick * 1.35f, catchPitchKick, adultCatchPunch * 1.2f);
                    break;
                case ThreatBeat.RareCatch:
                    // Quieter than PreyCatch and FlyCatch, which are raised around it. The toast is the callout.
                    Spike(0.28f, new Color(0.72f, 0.88f, 0.45f, 1f));
                    break;
                case ThreatBeat.PerchAmbush:
                    // Harder than a dive: one hit ended it.
                    Spike(1f, aggroFlashColor);
                    KickAdult(diveFovKick, divePitchKick, adultShieldPunch * 1.4f);
                    break;
            }
        }

        private void KickAdult(float fov, float pitch, float punch)
        {
            if (chaseCamera == null) return;
            chaseCamera.KickFov(fov, pitch);
            chaseCamera.Punch(punch);
        }

        private void Spike(float alpha, Color color)
        {
            if (alpha < flashAlpha) return;
            flashAlpha = alpha;
            flashColor = color;
            settled = false;
        }

        private float HungerThreat()
        {
            if (hunger == null || hungerDangerThreshold <= 0f) return 0f;
            return Mathf.Clamp01(Mathf.InverseLerp(hungerDangerThreshold, 0f, hunger.Normalized));
        }

        private static float MaxThreat(FishPredator[] predators)
        {
            if (predators == null) return 0f;
            float max = 0f;
            for (int i = 0; i < predators.Length; i++)
            {
                FishPredator predator = predators[i];
                if (predator == null) continue;
                if (predator.Threat > max) max = predator.Threat;
            }
            return max;
        }

        private static float MaxThreat(BirdPredator[] predators)
        {
            if (predators == null) return 0f;
            float max = 0f;
            for (int i = 0; i < predators.Length; i++)
            {
                BirdPredator predator = predators[i];
                if (predator == null) continue;
                if (predator.Threat > max) max = predator.Threat;
            }
            return max;
        }

        private void RefreshBirds()
        {
            // Birds are spawned at run time and replaced when a network session starts or ends.
            birdRefreshTimer -= Time.unscaledDeltaTime;
            if (birdRefreshTimer > 0f) return;
            birds = FindObjectsByType<BirdPredator>();
            birdRefreshTimer = 0.5f;
        }

                private static float Smooth(float current, ref float velocity, float target, float smoothTime)
        {
            if (smoothTime <= 0.0001f) return Mathf.Clamp01(target);
            return Mathf.Clamp01(Mathf.SmoothDamp(current, target, ref velocity, smoothTime));
        }

        private void PushRumble(float fishThreat, float birdThreat)
        {
            if (topDownCamera != null)
            {
                float freq = Mathf.Lerp(rumbleFrequencyMin, rumbleFrequencyMax, fishThreat);
                topDownCamera.SetRumble(fishThreat * nymphRumbleAmplitude, freq);
            }
            if (chaseCamera != null)
            {
                float freq = Mathf.Lerp(rumbleFrequencyMin, rumbleFrequencyMax, birdThreat);
                chaseCamera.SetRumble(birdThreat * adultRumbleAmplitude, freq);
            }
        }

        private void PublishIntensity(float intensity)
        {
            if (run != null) run.SetThreatIntensity(intensity);
        }

        private void Subscribe()
        {
            if (subscribed) return;
            run = RunState.Instance;
            if (run == null) return;
            run.Feedback += OnBeat;
            subscribed = true;
        }

        private void EnsureVolume()
        {
            if (volumeBound) return;
            if (volume == null)
            {
                volume = gameObject.AddComponent<Volume>();
                volume.isGlobal = true;
                volume.priority = 100f;
            }

            // The pipeline default profile is priority 0. Stay above it or these overrides never show.
            volume.weight = 1f;
            if (!volume.isGlobal) volume.isGlobal = true;
            if (volume.priority < 50f) volume.priority = 100f;

            // .profile is an instance, so driving it does not write the shared profile asset.
            VolumeProfile profile = volume.sharedProfile == null ? null : volume.profile;
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                volume.profile = profile;
            }
            profile.hideFlags = HideFlags.DontSave;

            vignette = Bind<Vignette>(profile);
            colorAdjustments = Bind<ColorAdjustments>(profile);
            chromaticAberration = Bind<ChromaticAberration>(profile);
            vignette.rounded.overrideState = true;
            vignette.rounded.value = false;
            vignette.center.overrideState = true;
            vignette.center.value = new Vector2(0.5f, 0.5f);
            vignette.smoothness.overrideState = true;
            vignette.smoothness.value = vignetteSmoothness;
            volumeBound = true;
        }

        private static T Bind<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet(out T component)) component = profile.Add<T>(true);
            component.active = true;
            return component;
        }

        private void ApplyVolume(float predator, float hungerThreat)
        {
            if (!volumeBound) return;

            float wave = 0.5f + 0.5f * Mathf.Sin(pulsePhase);
            float pulse = 1f - pulseDepth * (1f - wave);
            float vignetteAmount = predator * pulse * vignetteAggro + hungerThreat * vignetteHunger + flashAlpha * 0.2f;

            vignette.intensity.overrideState = true;
            vignette.intensity.value = Mathf.Clamp01(vignetteAmount);
            vignette.color.overrideState = true;
            vignette.color.value = Color.Lerp(hungerTint, aggroTint, Mathf.Clamp01(predator * 2f));

            colorAdjustments.postExposure.overrideState = true;
            colorAdjustments.postExposure.value = -Mathf.Max(predator, hungerThreat) * maxExposureDrop;
            colorAdjustments.saturation.overrideState = true;
            // The marsh grade's own saturation (style B pulls colour back a little) with the hunger drain on top.
            colorAdjustments.saturation.value = Mathf.Clamp(MarshColorGrade.Saturation - hungerThreat * hungerDesaturation, -100f, 100f);
            colorAdjustments.colorFilter.overrideState = true;
            Color filter = Color.Lerp(Color.white, hungerFilter, hungerThreat);
            colorAdjustments.colorFilter.value = Color.Lerp(filter, aggroFilter, predator);

            chromaticAberration.intensity.overrideState = true;
            chromaticAberration.intensity.value = Mathf.Clamp01(predator * maxChromatic + flashAlpha * flashChromatic);
        }

        private void EnablePostProcessing()
        {
            if (topDownCamera != null) Enable(topDownCamera.GetComponent<Camera>());
            if (chaseCamera != null) Enable(chaseCamera.GetComponent<Camera>());
        }

        private static void Enable(Camera camera)
        {
            if (camera == null) return;
            camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        }

        private void CreateEdgeTexture()
        {
            edgeTex = new Texture2D(EdgeTextureSize, EdgeTextureSize, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.HideAndDontSave,
                name = "ThreatEdge"
            };

            var pixels = new Color32[EdgeTextureSize * EdgeTextureSize];
            float half = (EdgeTextureSize - 1) * 0.5f;
            for (int y = 0; y < EdgeTextureSize; y++)
            {
                for (int x = 0; x < EdgeTextureSize; x++)
                {
                    float nx = (x - half) / half;
                    float ny = (y - half) / half;
                    float radius = Mathf.Sqrt(nx * nx + ny * ny);
                    float edge = Mathf.Clamp01(Mathf.InverseLerp(0.42f, 1.12f, radius));
                    edge = edge * edge * (3f - 2f * edge);
                    pixels[y * EdgeTextureSize + x] = new Color32(255, 255, 255, (byte)(edge * 255f));
                }
            }

            edgeTex.SetPixels32(pixels);
            edgeTex.Apply(false, true);
        }
    }
}
