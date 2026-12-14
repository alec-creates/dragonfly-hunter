namespace DragonflyHunter.Core
{
    /// <summary>
    /// One resolved strike. Apply it with <see cref="BugCombatant.ApplyAttacker"/> and
    /// <see cref="BugCombatant.ApplyDefender"/>: vitality changes only when <see cref="UpdatesVitality"/> is set,
    /// and the cooldown starts only when <see cref="Committed"/> is set.
    /// <see cref="Killed"/> and <see cref="Eaten"/> are the same moment. The bite that drops vitality to zero is a meal.
    /// </summary>
    public readonly struct BugStrikeResult
    {
        public readonly StrikeOutcome Outcome;
        public readonly float Damage;
        public readonly float DefenderVitality;
        public readonly float AttackerCooldown;
        public readonly bool Committed;
        public readonly bool UpdatesVitality;
        public readonly KillReward Reward;

        public BugStrikeResult(
            StrikeOutcome outcome,
            float damage,
            float defenderVitality,
            float attackerCooldown,
            bool committed,
            bool updatesVitality,
            KillReward reward)
        {
            Outcome = outcome;
            Damage = damage;
            DefenderVitality = defenderVitality;
            AttackerCooldown = attackerCooldown;
            Committed = committed;
            UpdatesVitality = updatesVitality;
            Reward = reward;
        }

        public bool Landed => Outcome == StrikeOutcome.Hit || Outcome == StrikeOutcome.Eaten;
        public bool Killed => Outcome == StrikeOutcome.Eaten;
        public bool Eaten => Outcome == StrikeOutcome.Eaten;
    }
}
