namespace DragonflyHunter.Core
{
    /// <summary>
    /// What one bug brings to <see cref="BugVisibility.Combine(float, in VisibilityFactors)"/>, apart from the weather.
    /// <see cref="Open"/> is a plain bug in the open with no parts and no stillness.
    /// </summary>
    public readonly struct VisibilityFactors
    {
        public static readonly VisibilityFactors Open = new VisibilityFactors(1f, 1f, 0f, 0f);

        /// <summary>0..1 multiplier from the surroundings: 1 in the open, <see cref="BugVisibility.InCover"/> inside a hiding plant.</summary>
        public readonly float Camouflage;
        /// <summary>The parts build's <see cref="Stat.Visibility"/> multiplier (1 with no parts; above 1 for a showy build).</summary>
        public readonly float Parts;
        /// <summary>0..1 charge from the bug's <see cref="StillnessTracker"/>.</summary>
        public readonly float Stillness;
        /// <summary>0..1 share of visibility a full stillness charge removes (a mantis hides far better than a moth).</summary>
        public readonly float StillnessReduction;

        public VisibilityFactors(float camouflage, float parts, float stillness, float stillnessReduction)
        {
            Camouflage = Unit(camouflage, 1f);
            Parts = float.IsNaN(parts) || float.IsInfinity(parts) || parts < 0f ? 1f : parts;
            Stillness = Unit(stillness, 0f);
            StillnessReduction = Unit(stillnessReduction, 0f);
        }

        /// <summary>The same bug, now inside (or out of) a hiding plant.</summary>
        public VisibilityFactors InCover(bool covered) =>
            covered ? new VisibilityFactors(Camouflage * BugVisibility.InCover, Parts, Stillness, StillnessReduction) : this;

        private static float Unit(float value, float fallback)
        {
            if (float.IsNaN(value)) return fallback;
            if (value < 0f) return 0f;
            return value > 1f ? 1f : value;
        }
    }
}
