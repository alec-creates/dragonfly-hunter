namespace DragonflyHunter.Core
{
    /// <summary>
    /// The combat profile a bug carries for the cannibal rules (<see cref="NpcRivalRules"/>): stage, instar, vitality
    /// and hatch protection. <see cref="Unknown"/> (the default) marks a bug with no hatched combat body, which is
    /// never judged as a rival.
    /// </summary>
    public readonly struct NpcAiCombat
    {
        public static readonly NpcAiCombat Unknown = default;

        public readonly bool IsKnown;
        public readonly LifeStageId Stage;
        public readonly int Instar;
        /// <summary>Current vitality. Only rivals read it; the deciding bug's own value is ignored.</summary>
        public readonly float Vitality;
        public readonly float SpawnProtectionRemaining;

        public NpcAiCombat(LifeStageId stage, int instar, float vitality, float spawnProtectionRemaining)
        {
            IsKnown = true;
            Stage = stage;
            Instar = instar;
            Vitality = vitality;
            SpawnProtectionRemaining = spawnProtectionRemaining;
        }
    }
}
