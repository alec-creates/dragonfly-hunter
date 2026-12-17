using DragonflyHunter.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Style B's colour grade: a global post-processing volume whose white balance, split toning, lift/gamma/gain,
    /// contrast and bloom follow the <see cref="MarshDayCycle"/> through the palette's day, sunset and night grades
    /// (<see cref="MarshPalette.GradeAt(float, float)"/>), and turn to the murk's grade under water. URP has no true
    /// volumetric light, so this is where the warm gold of the concepts comes from. It sits above the scene's base
    /// volume (tonemapping) and below the threat effects, and leaves exposure and saturation to them: its own exposure
    /// rides on the gain. Built at run time, so no profile asset is written.
    /// </summary>
    public sealed class MarshColorGrade : MonoBehaviour
    {
        // Above MarshPostVolume (1), below ThreatVolume (100).
        private const float Priority = 10f;

        private MarshDayCycle cycle;
        private MarshHaze haze;
        private MarshPalette palette;
        private Volume volume;
        private VolumeProfile profile;
        private WhiteBalance whiteBalance;
        private SplitToning splitToning;
        private LiftGammaGain liftGammaGain;
        private ColorAdjustments colorAdjustments;
        private Bloom bloom;

        /// <summary>
        /// The grade's saturation this frame (0 with no marsh). The threat effects' volume owns the saturation setting and
        /// adds its hunger desaturation on top of this, so the two never fight.
        /// </summary>
        public static float Saturation { get; private set; }

        /// <summary>The grade applied this frame, for tests and look tuning.</summary>
        public MarshPalette.Grade Current { get; private set; } = MarshPalette.Grade.Neutral;

        public void Configure(MarshDayCycle dayCycle, MarshHaze marshHaze, MarshPalette colours)
        {
            cycle = dayCycle;
            haze = marshHaze;
            palette = colours;
        }

        private void Awake()
        {
            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            profile.name = "MarshColorGrade (runtime)";
            profile.hideFlags = HideFlags.DontSave;
            whiteBalance = profile.Add<WhiteBalance>();
            splitToning = profile.Add<SplitToning>();
            liftGammaGain = profile.Add<LiftGammaGain>();
            colorAdjustments = profile.Add<ColorAdjustments>();
            bloom = profile.Add<Bloom>();

            var go = new GameObject("MarshColorGradeVolume");
            go.transform.SetParent(transform, false);
            volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = Priority;
            volume.weight = 1f;
            volume.sharedProfile = profile;
        }

        private void OnDestroy()
        {
            Saturation = 0f;
            if (profile == null) return;
            foreach (VolumeComponent component in profile.components) Destroy(component);
            Destroy(profile);
        }

        private void LateUpdate()
        {
            if (palette == null) palette = MarshPalette.Load();
            float dusk = cycle != null ? cycle.Dusk : 0f;
            float water = haze != null ? haze.Water : 0f;
            Apply(palette.GradeAt(dusk, water));
        }

        private void Apply(MarshPalette.Grade g)
        {
            Current = g;
            whiteBalance.temperature.Override(g.temperature);
            whiteBalance.tint.Override(g.tint);
            splitToning.shadows.Override(g.splitShadows);
            splitToning.highlights.Override(g.splitHighlights);
            splitToning.balance.Override(g.splitBalance);
            liftGammaGain.lift.Override(g.lift);
            liftGammaGain.gamma.Override(g.gamma);
            liftGammaGain.gain.Override(g.GainWithExposure());
            colorAdjustments.contrast.Override(g.contrast);
            colorAdjustments.saturation.Override(g.saturation);
            Saturation = g.saturation;
            bloom.intensity.Override(g.bloom);
        }
    }
}
