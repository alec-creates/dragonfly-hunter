using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// When sunbeams show (<see cref="SunRayRules"/>). Plain C#; <see cref="MarshGenSettings.ToSunRayTuning"/> fills one
    /// from the settings asset. Cloud values are on the sky's 0 to 1 coverage scale (<see cref="MarshSkySettings"/>).
    /// </summary>
    public sealed class SunRayTuning
    {
        /// <summary>At or below this cloud coverage the sky counts as clear: clouds alone make no beams.</summary>
        public float ClearSkyCover { get; set; } = 0.15f;
        /// <summary>Coverage above <see cref="ClearSkyCover"/> over which broken cloud brings beams in fully.</summary>
        public float CloudRamp { get; set; } = 0.3f;
        /// <summary>From this coverage up, thick cloud starts hiding the sun (gone at full, opaque cover).</summary>
        public float OvercastCover { get; set; } = 0.8f;
        /// <summary>How much broken cloud alone lights a beam, 0 to 1.</summary>
        public float CloudWeight { get; set; } = 0.6f;
        /// <summary>How much reeds, rocks or logs between the beam and the sun light it, 0 to 1.</summary>
        public float CanopyWeight { get; set; } = 1f;
        /// <summary>Degrees above the horizon treeline over which a low sun stops streaming through the far trees.</summary>
        public float TreelineMargin { get; set; } = 10f;

        public SunRayTuning Sanitized()
        {
            var t = (SunRayTuning)MemberwiseClone();
            t.ClearSkyCover = Mathf.Clamp01(ClearSkyCover);
            t.CloudRamp = Mathf.Max(0.01f, CloudRamp);
            t.OvercastCover = Mathf.Clamp(OvercastCover, 0f, 0.99f);
            t.CloudWeight = Mathf.Clamp01(CloudWeight);
            t.CanopyWeight = Mathf.Clamp01(CanopyWeight);
            t.TreelineMargin = Mathf.Max(0.1f, TreelineMargin);
            return t;
        }
    }
}
