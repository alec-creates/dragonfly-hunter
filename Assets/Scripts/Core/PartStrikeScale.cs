namespace DragonflyHunter.Core
{
    /// <summary>
    /// How a bug's parts change its bite: <see cref="Damage"/> multiplies the damage a landed bite deals and
    /// <see cref="Reach"/> the strike range it may bite from. Measured against the species' default parts, so a bug
    /// wearing its own defaults bites exactly as its combat tuning says, and a swapped mouth or foreleg adds or takes
    /// away only the difference (Crushing Mandibles on a dragonfly: 1.20 / 1.10, about +9%).
    /// </summary>
    public readonly struct PartStrikeScale
    {
        /// <summary>No change: what a bug without a build, or wearing its defaults, gets.</summary>
        public static readonly PartStrikeScale None = new PartStrikeScale(1f, 1f);

        /// <summary>Limits on either scale, so a corrupt or replicated build cannot make a bite free or endless.</summary>
        public const float Min = 0.2f;
        public const float Max = 3f;

        public readonly float Damage;
        public readonly float Reach;

        public PartStrikeScale(float damage, float reach)
        {
            Damage = Sane(damage);
            Reach = Sane(reach);
        }

        /// <summary>
        /// The scale <paramref name="build"/> gives a bite. <paramref name="afterDart"/> is the first bite after a dart,
        /// which Snapping Jaws hit harder. A null build is <see cref="None"/>.
        /// </summary>
        public static PartStrikeScale For(PartBuild build, bool afterDart)
        {
            if (build == null) return None;
            PartCondition state = afterDart ? PartCondition.AfterDart : PartCondition.None;
            PartBuild defaults = PartsEvolutionService.DefaultBuild(build.Species);
            return new PartStrikeScale(
                Relative(build, defaults, Stat.BiteDamage, state),
                Relative(build, defaults, Stat.StrikeReach, state));
        }

        private static float Relative(PartBuild build, PartBuild defaults, Stat stat, PartCondition state)
        {
            float own = PartsEvolutionRules.Multiplier(build.PartBonusFor(stat, state));
            float baseline = defaults != null ? PartsEvolutionRules.Multiplier(defaults.PartBonusFor(stat, state)) : 1f;
            return baseline > 0f ? own / baseline : own;
        }

        private static float Sane(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value)) return 1f;
            return value < Min ? Min : value > Max ? Max : value;
        }
    }
}
