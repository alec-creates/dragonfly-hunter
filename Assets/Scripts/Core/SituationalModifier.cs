namespace DragonflyHunter.Core
{
    /// <summary>A <see cref="StatModifier"/> that only applies while every flag in <see cref="When"/> holds.</summary>
    public readonly struct SituationalModifier
    {
        public readonly PartCondition When;
        public readonly Stat Stat;
        public readonly float Bonus;

        public SituationalModifier(PartCondition when, Stat stat, float bonus)
        {
            When = when;
            Stat = stat;
            Bonus = bonus;
        }

        public bool AppliesIn(PartCondition state) => (state & When) == When;
    }
}
