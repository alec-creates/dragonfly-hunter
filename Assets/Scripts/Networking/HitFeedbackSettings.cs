using DragonflyHunter.Core;
using UnityEngine;
using UnityEngine.Audio;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Tuning for what a landed bite looks, sounds and feels like (see <see cref="HitFeedback"/>). Data only: the
    /// asset lives at Resources/HitFeedbackSettings so every scene and build finds it; without it the defaults below
    /// play. <see cref="Intensity"/> scales every visual at once (particles, flash, shake, red edge); volumes are
    /// separate, and the dragonfly wing buzz is not touched by any of this.
    /// </summary>
    [CreateAssetMenu(fileName = "HitFeedbackSettings", menuName = "Dragonfly Hunter/Hit Feedback Settings")]
    public sealed class HitFeedbackSettings : ScriptableObject
    {
        public const string ResourcePath = "HitFeedbackSettings";

        [Header("Overall")]
        [Tooltip("Master scale for every visual: particle count, flash, shake and the red edge. 0 turns them off.")]
        [Range(0f, 2f)] [SerializeField] private float intensity = 1f;
        [Tooltip("Hits further than this from the camera, in metres, show and sound nothing on this machine.")]
        [SerializeField] private float effectRange = 40f;
        [Tooltip("Time scale during a hit-stop. Near zero is a freeze.")]
        [Range(0f, 1f)] [SerializeField] private float hitStopTimeScale = 0.05f;
        [Tooltip("Optional mixer group for the hit sounds. Empty uses the game mixer's Effects bus.")]
        [SerializeField] private AudioMixerGroup sfxGroup;

        [Header("Bite")]
        [Tooltip("Flecks thrown from the contact point on a bite (before intensity).")]
        [SerializeField] private int biteFlecks = 6;
        [SerializeField] private float fleckSpeed = 2.4f;
        [SerializeField] private float fleckSize = 0.07f;
        [SerializeField] private float fleckLifetime = 0.28f;
        [SerializeField] private Color fleckColor = new Color(0.86f, 0.92f, 0.62f, 0.9f);
        [Tooltip("Attacker-only pause on a bite, in seconds.")]
        [SerializeField] private float biteHitStop = 0.045f;
        [Tooltip("Attacker-only camera kick on a bite, in metres.")]
        [SerializeField] private float biteShake = 0.05f;
        [Range(0f, 1f)] [SerializeField] private float biteVolume = 0.5f;
        [Tooltip("Random pitch spread either side of 1, so repeated bites do not sound identical.")]
        [Range(0f, 0.5f)] [SerializeField] private float bitePitchJitter = 0.12f;
        [SerializeField] private AudioClip biteClip;

        [Header("Dash hit")]
        [Tooltip("Sparks thrown along the dart on a dash hit (before intensity).")]
        [SerializeField] private int dashSparks = 9;
        [SerializeField] private float sparkSpeed = 6.5f;
        [SerializeField] private float sparkSize = 0.05f;
        [SerializeField] private float sparkLifetime = 0.18f;
        [SerializeField] private Color sparkColor = new Color(0.85f, 0.95f, 1f, 1f);
        [Tooltip("Length, in metres, of the swoosh streak drawn behind the contact point along the dart.")]
        [SerializeField] private float streakLength = 2.6f;
        [SerializeField] private float streakWidth = 0.07f;
        [SerializeField] private float streakSeconds = 0.22f;
        [SerializeField] private Color streakColor = new Color(0.8f, 0.92f, 1f, 0.55f);
        [Tooltip("Speed, in m/s, added to the victim away from the attacker on a dash hit.")]
        [SerializeField] private float dashKnockback = 4f;
        [SerializeField] private float dashHitStop = 0.055f;
        [SerializeField] private float dashShake = 0.08f;
        [Range(0f, 1f)] [SerializeField] private float dashVolume = 0.55f;
        [Range(0f, 0.5f)] [SerializeField] private float dashPitchJitter = 0.08f;
        [SerializeField] private AudioClip dashClip;

        [Header("Victim flash")]
        [SerializeField] private float flashSeconds = 0.08f;
        [Tooltip("How far the victim's colour goes to white at the start of the flash (before intensity).")]
        [Range(0f, 1f)] [SerializeField] private float flashStrength = 0.75f;

        [Header("Getting hit (victim's screen)")]
        [Tooltip("Peak opacity of the red screen edge on the bitten player's screen (before intensity).")]
        [Range(0f, 1f)] [SerializeField] private float hurtEdgeAlpha = 0.32f;
        [SerializeField] private float hurtEdgeSeconds = 0.4f;
        [SerializeField] private Color hurtEdgeColor = new Color(0.85f, 0.08f, 0.06f, 1f);
        [Range(0f, 1f)] [SerializeField] private float hurtVolume = 0.45f;
        [SerializeField] private AudioClip hurtClip;

        [Header("Catch (catcher's machine only)")]
        [Tooltip("Scale for a catch's flecks and hitmarker, on top of Intensity. Catches stay softer than bites. 0 turns them off.")]
        [Range(0f, 2f)] [SerializeField] private float catchIntensity = 0.6f;
        [SerializeField] private int catchFlecks = 10;
        [SerializeField] private Color catchFleckColor = new Color(0.95f, 0.9f, 0.7f, 0.85f);
        [Range(0f, 1f)] [SerializeField] private float catchVolume = 0.35f;
        [Range(0f, 0.5f)] [SerializeField] private float catchPitchJitter = 0.15f;
        [Tooltip("Size of the catch hitmarker against a bite's. 0 shows none.")]
        [SerializeField] private float catchHitmarkerScale = 0.7f;
        [SerializeField] private AudioClip catchClip;
        [Tooltip("Pause on catching live prey, in seconds (kept between 0.04 and 0.06; 0 turns it off).")]
        [SerializeField] private float catchHitStop = HitStopRules.CatchSeconds;
        [Tooltip("Volume of the chitin crunch under the catch's pop. Leaves and nectar have none.")]
        [Range(0f, 1f)] [SerializeField] private float catchCrunchVolume = 0.35f;
        [Tooltip("Pause on a catch made by an intercept dash, in seconds.")]
        [SerializeField] private float interceptHitStop = HitStopRules.InterceptCatchSeconds;
        [Tooltip("Extra camera kick on an intercept catch, in metres.")]
        [SerializeField] private float interceptShake = 0.1f;
        [Range(0f, 1f)] [SerializeField] private float interceptCrunchVolume = 0.5f;

        [Header("Hitmarker (attacker's screen)")]
        [Tooltip("Length, in pixels at 1080p, of each of the four ticks around the screen centre. 0 turns the hitmarker off.")]
        [SerializeField] private float hitmarkerSize = 9f;
        [Tooltip("Gap, in pixels at 1080p, between the screen centre and where each tick starts.")]
        [SerializeField] private float hitmarkerGap = 6f;
        [SerializeField] private float hitmarkerThickness = 2f;
        [Tooltip("How long the hitmarker takes to fade out, in seconds.")]
        [SerializeField] private float hitmarkerSeconds = 0.22f;
        [SerializeField] private Color hitmarkerColor = new Color(1f, 1f, 1f, 0.9f);
        [Tooltip("Size multiplier for a dash hit's hitmarker.")]
        [SerializeField] private float dashHitmarkerScale = 1.25f;

        [Header("Particle materials (built by Dragonfly Hunter > Build Hit Feedback Settings)")]
        [SerializeField] private Material fleckMaterial;
        [SerializeField] private Material sparkMaterial;

        public float Intensity => Mathf.Max(0f, intensity);
        public float EffectRange => effectRange;
        public float HitStopTimeScale => hitStopTimeScale;
        public AudioMixerGroup SfxGroup => sfxGroup;

        public int BiteFlecks => biteFlecks;
        public float FleckSpeed => fleckSpeed;
        public float FleckSize => fleckSize;
        public float FleckLifetime => fleckLifetime;
        public Color FleckColor => fleckColor;
        public float BiteHitStop => biteHitStop;
        public float BiteShake => biteShake;
        public float BiteVolume => biteVolume;
        public float BitePitchJitter => bitePitchJitter;
        public AudioClip BiteClip => biteClip;

        public int DashSparks => dashSparks;
        public float SparkSpeed => sparkSpeed;
        public float SparkSize => sparkSize;
        public float SparkLifetime => sparkLifetime;
        public Color SparkColor => sparkColor;
        public float StreakLength => streakLength;
        public float StreakWidth => streakWidth;
        public float StreakSeconds => streakSeconds;
        public Color StreakColor => streakColor;
        public float DashKnockback => dashKnockback;
        public float DashHitStop => dashHitStop;
        public float DashShake => dashShake;
        public float DashVolume => dashVolume;
        public float DashPitchJitter => dashPitchJitter;
        public AudioClip DashClip => dashClip;

        public float FlashSeconds => flashSeconds;
        public float FlashStrength => flashStrength;

        public float HurtEdgeAlpha => hurtEdgeAlpha;
        public float HurtEdgeSeconds => hurtEdgeSeconds;
        public Color HurtEdgeColor => hurtEdgeColor;
        public float HurtVolume => hurtVolume;
        public AudioClip HurtClip => hurtClip;

        public float CatchIntensity => Mathf.Max(0f, catchIntensity);
        public int CatchFlecks => catchFlecks;
        public Color CatchFleckColor => catchFleckColor;
        public float CatchVolume => catchVolume;
        public float CatchPitchJitter => catchPitchJitter;
        public float CatchHitmarkerScale => catchHitmarkerScale;
        public AudioClip CatchClip => catchClip;
        public float CatchHitStop => catchHitStop;
        public float CatchCrunchVolume => catchCrunchVolume;
        public float InterceptHitStop => interceptHitStop;
        public float InterceptShake => interceptShake;
        public float InterceptCrunchVolume => interceptCrunchVolume;

        public float HitmarkerSize => hitmarkerSize;
        public float HitmarkerGap => hitmarkerGap;
        public float HitmarkerThickness => hitmarkerThickness;
        public float HitmarkerSeconds => hitmarkerSeconds;
        public Color HitmarkerColor => hitmarkerColor;
        public float DashHitmarkerScale => dashHitmarkerScale;

        public Material FleckMaterial => fleckMaterial;
        public Material SparkMaterial => sparkMaterial;

        /// <summary>The project's asset, or the defaults above if it is missing.</summary>
        public static HitFeedbackSettings Load()
        {
            HitFeedbackSettings settings = Resources.Load<HitFeedbackSettings>(ResourcePath);
            if (settings != null) return settings;
            settings = CreateInstance<HitFeedbackSettings>();
            settings.hideFlags = HideFlags.DontSave;
            return settings;
        }
    }
}
