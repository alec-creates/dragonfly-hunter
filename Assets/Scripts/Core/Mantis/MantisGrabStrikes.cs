namespace DragonflyHunter.Core
{
    /// <summary>
    /// Turns the damage a <see cref="MantisGrab"/> reports (the latch or a hold step) into a <see cref="BugStrikeResult"/>
    /// the existing combat code applies and announces like a bite: a hit, or a meal with the same kill reward
    /// <see cref="PvpStrikeRules"/> grants. A grab never touches the mantis's own bite cooldown, so the result carries
    /// no attacker cooldown and the host must not apply it to the attacker.
    /// </summary>
    public static class MantisGrabStrikes
    {
        /// <summary>
        /// <paramref name="damage"/> dealt to <paramref name="defender"/>. Returns <c>default</c> (<see cref="StrikeOutcome.Invalid"/>, nothing to
        /// apply) for no damage, a bad number or a bug already dead. Damage is capped at the defender's vitality.
        /// </summary>
        public static BugStrikeResult Damage(in BugCombatant defender, float damage, PvpCombatConfig config)
        {
            if (config == null) throw new System.ArgumentNullException(nameof(config));
            if (float.IsNaN(damage) || float.IsInfinity(damage) || damage <= 0f) return default;
            if (!defender.IsAlive || !(defender.Vitality > 0f)) return default;

            if (damage > defender.Vitality) damage = defender.Vitality;
            float next = defender.Vitality - damage;
            if (next > 0f) return new BugStrikeResult(StrikeOutcome.Hit, damage, next, 0f, true, true, default);

            bool player = defender.IsPlayer;
            var reward = new KillReward(
                true,
                player ? config.PlayerHungerFraction : config.NpcHungerFraction,
                player ? config.PlayerKillEcoPoints : config.NpcKillEcoPoints,
                player);
            return new BugStrikeResult(StrikeOutcome.Eaten, damage, 0f, 0f, true, true, reward);
        }
    }
}
