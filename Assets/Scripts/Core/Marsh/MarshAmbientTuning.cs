using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The numbers <see cref="MarshAmbientPlanner"/> places ambient life with, as plain C# so tests can build one with
    /// <c>new</c>. <see cref="MarshGenSettings.ToAmbientTuning"/> fills one from the settings asset. Distances are metres.
    /// </summary>
    public sealed class MarshAmbientTuning
    {
        /// <summary>Share of each pond's open water that lily pads cover.</summary>
        public float LilyPadCoverage { get; set; } = 0.16f;
        public float LilyPadSizeMin { get; set; } = 0.45f;
        public float LilyPadSizeMax { get; set; } = 1.1f;
        /// <summary>Open water kept between the pads and the shoreline.</summary>
        public float LilyPadShoreGap { get; set; } = 0.8f;
        /// <summary>Chance a new pad grows beside an earlier one, so pads gather in loose rafts.</summary>
        public float LilyPadClumping { get; set; } = 0.65f;
        public float LilyFlowerChance { get; set; } = 0.15f;
        public int LilyPadsPerPondMax { get; set; } = 40;
        /// <summary>Pads at least this radius shelter a small bug from the rain (<see cref="MarshShelters.ForLilyPad"/>).</summary>
        public float LilyPadShelterMinSize { get; set; } = 0.85f;
        /// <summary>How high over a big pad a small bug stays sheltered.</summary>
        public float LilyPadShelterHeight { get; set; } = 0.45f;

        public float FireflyHeight { get; set; } = 1.7f;
        public float FlySwarmHeight { get; set; } = 1.4f;
        public int GlowClustersPerPond { get; set; } = 2;

        /// <summary>How tall the reed clumps stand, for sunbeams streaming through them.</summary>
        public float ReedHeight { get; set; } = 2.6f;
        /// <summary>How far past a reed bed's edge a sunbeam lands.</summary>
        public float SunbeamReedGap { get; set; } = 0.6f;
        public int SunbeamCount { get; set; } = 8;

        /// <summary>A copy with every value pulled into a range the planner can always work with.</summary>
        public MarshAmbientTuning Sanitized()
        {
            var t = (MarshAmbientTuning)MemberwiseClone();
            t.LilyPadCoverage = Mathf.Clamp(LilyPadCoverage, 0f, 0.6f);
            t.LilyPadSizeMin = Mathf.Max(0.1f, LilyPadSizeMin);
            t.LilyPadSizeMax = Mathf.Max(t.LilyPadSizeMin, LilyPadSizeMax);
            t.LilyPadShoreGap = Mathf.Max(0f, LilyPadShoreGap);
            t.LilyPadClumping = Mathf.Clamp01(LilyPadClumping);
            t.LilyFlowerChance = Mathf.Clamp01(LilyFlowerChance);
            t.LilyPadsPerPondMax = Mathf.Max(0, LilyPadsPerPondMax);
            t.LilyPadShelterMinSize = Mathf.Max(0f, LilyPadShelterMinSize);
            t.LilyPadShelterHeight = Mathf.Max(0f, LilyPadShelterHeight);
            t.FireflyHeight = Mathf.Max(0.2f, FireflyHeight);
            t.FlySwarmHeight = Mathf.Max(0.2f, FlySwarmHeight);
            t.GlowClustersPerPond = Mathf.Max(0, GlowClustersPerPond);
            t.ReedHeight = Mathf.Max(0.1f, ReedHeight);
            t.SunbeamReedGap = Mathf.Max(0f, SunbeamReedGap);
            t.SunbeamCount = Mathf.Max(0, SunbeamCount);
            return t;
        }
    }
}
