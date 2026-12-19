using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// The tell before a dive, on every machine: when the bird commits, its call rings out and a soft shadow appears
    /// on the ground below it, growing darker and tighter as it drops. Reads the shared phase, so clients see the same
    /// warning the host decided on. Late in a marsh run the cue grows with the danger (<see cref="NightThreatRules"/>): from
    /// Dusk the shadow is wider, darker and redder and the call drops in pitch, and at Night it is at its starkest. Every
    /// machine reads the same shared run clock, so clients see the same escalation.
    /// </summary>
    public class BirdWarningCue : MonoBehaviour
    {
        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");

        [SerializeField] private BirdPredator bird;
        [SerializeField] private Renderer shadow;
        [SerializeField] private AudioSource callSource;
        [SerializeField] private AudioClip callClip;
        [Tooltip("Height the shadow sits at: just above the water and lily pads.")]
        [SerializeField] private float groundHeight = 0.12f;
        [Tooltip("Shadow width when the bird is high, and right before it reaches the ground.")]
        [SerializeField] private Vector2 shadowSizeHighLow = new Vector2(5f, 1.6f);
        [Tooltip("Height at which the shadow is at its widest and faintest.")]
        [SerializeField] private float highHeight = 20f;
        [SerializeField, Range(0f, 1f)] private float maxShadowAlpha = 0.6f;
        [Tooltip("Seconds for the shadow to fade in or out.")]
        [SerializeField] private float fadeSeconds = 0.35f;
        [Tooltip("Shadow colour at full Night intensity; it blends toward this as the run's threat climbs.")]
        [SerializeField] private Color nightShadowColor = new Color(0.35f, 0.02f, 0.02f, 1f);
        [Tooltip("Call pitch at full Night intensity: lower sounds bigger and closer.")]
        [SerializeField, Range(0.5f, 1f)] private float nightCallPitch = 0.82f;

        private MaterialPropertyBlock block;
        private Color shadowColor = Color.black;
        private float alpha;
        private BirdPredator.Phase lastPhase;
        private MarshDayCycle dayCycle;

        private void Awake()
        {
            block = new MaterialPropertyBlock();
            GameAudio.Route(callSource, AudioBus.Creatures);
            if (shadow != null)
            {
                if (shadow.sharedMaterial != null && shadow.sharedMaterial.HasProperty(BaseColorId))
                    shadowColor = shadow.sharedMaterial.GetColor(BaseColorId);
                shadow.enabled = false;
            }
            if (bird != null) lastPhase = bird.CurrentPhase;
            dayCycle = FindAnyObjectByType<MarshDayCycle>();
        }

        private void LateUpdate()
        {
            if (bird == null) return;
            BirdPredator.Phase phase = bird.CurrentPhase;
            float intensity = NightThreatRules.WarningIntensity(dayCycle != null ? dayCycle.ThreatLevel : 0f);
            if (phase == BirdPredator.Phase.Warning && lastPhase != BirdPredator.Phase.Warning && callSource != null && callClip != null)
            {
                callSource.pitch = Mathf.Lerp(1f, nightCallPitch, intensity);
                callSource.PlayOneShot(callClip);
            }
            lastPhase = phase;

            if (shadow == null) return;
            bool show = phase == BirdPredator.Phase.Warning || phase == BirdPredator.Phase.Diving;
            float step = fadeSeconds > 0f ? Time.deltaTime / fadeSeconds : 1f;
            alpha = Mathf.MoveTowards(alpha, show ? 1f : 0f, step);
            shadow.enabled = alpha > 0.001f;
            if (!shadow.enabled) return;

            Vector3 p = bird.transform.position;
            float low = 1f - Mathf.Clamp01((p.y - groundHeight) / Mathf.Max(0.1f, highHeight));
            float size = Mathf.Lerp(shadowSizeHighLow.x, shadowSizeHighLow.y, low) * (1f + 0.35f * intensity);
            Transform t = shadow.transform;
            t.SetPositionAndRotation(new Vector3(p.x, groundHeight, p.z), Quaternion.Euler(90f, 0f, 0f));
            t.localScale = Vector3.one * size; // the bird root is never scaled, so this is the world size

            Color c = Color.Lerp(shadowColor, nightShadowColor, intensity);
            float strongest = Mathf.Lerp(maxShadowAlpha, Mathf.Max(maxShadowAlpha, 0.9f), intensity);
            c.a = strongest * alpha * Mathf.Lerp(0.55f, 1f, low);
            shadow.GetPropertyBlock(block);
            block.SetColor(BaseColorId, c);
            shadow.SetPropertyBlock(block);
        }
    }
}
