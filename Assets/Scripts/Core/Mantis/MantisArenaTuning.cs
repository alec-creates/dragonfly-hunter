namespace DragonflyHunter.Core
{
    /// <summary>
    /// The mantis adult row for PvP, defaulting to the same constants <see cref="SpeciesCombatTuning"/> already uses so the
    /// asset and the code agree until someone tunes it.
    /// </summary>
    public readonly struct MantisArenaTuning
    {
        public static readonly MantisArenaTuning Default = new MantisArenaTuning(
            SpeciesCombatTuning.MantisAdultVitality, SpeciesCombatTuning.MantisAdultSize,
            SpeciesCombatTuning.MantisAdultDamage, MantisRules.LungeCooldown, MantisRules.LungeRange);

        public readonly float AdultVitality;
        public readonly float AdultSize;
        public readonly float BiteDamage;
        public readonly float BiteCooldown;
        public readonly float BiteRange;

        public MantisArenaTuning(float adultVitality, float adultSize, float biteDamage, float biteCooldown, float biteRange)
        {
            AdultVitality = MantisMath.AtLeast(adultVitality, 1f);
            AdultSize = MantisMath.AtLeast(adultSize, 0.1f);
            BiteDamage = MantisMath.AtLeast(biteDamage, 0.1f);
            BiteCooldown = MantisMath.AtLeast(biteCooldown, 0.1f);
            BiteRange = MantisMath.AtLeast(biteRange, 0.1f);
        }
    }
}
