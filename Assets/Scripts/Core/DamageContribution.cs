namespace DragonflyHunter.Core
{
    /// <summary>
    /// Damage one bug dealt to a victim who just died. The host keeps these for
    /// <see cref="PvpCombatConfig.AssistWindowSeconds"/> and passes them to <see cref="AssistRules"/>.
    /// Rows for the killer are the denominator, not an assist.
    /// </summary>
    public readonly struct DamageContribution
    {
        public readonly int AttackerId;
        public readonly int LineageId;
        public readonly SpeciesId Species;
        public readonly bool WasPlayer;
        public readonly float Damage;
        public readonly float SecondsAgo;

        public DamageContribution(
            int attackerId,
            int lineageId,
            SpeciesId species,
            bool wasPlayer,
            float damage,
            float secondsAgo)
        {
            AttackerId = attackerId;
            LineageId = lineageId;
            Species = species;
            WasPlayer = wasPlayer;
            Damage = damage;
            SecondsAgo = secondsAgo;
        }
    }
}
