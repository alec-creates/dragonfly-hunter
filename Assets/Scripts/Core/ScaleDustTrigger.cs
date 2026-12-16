namespace DragonflyHunter.Core
{
    /// <summary>
    /// Scale Dust Legs: when the wearer is hit, it drops dust that slows its attacker for the part's
    /// <see cref="PartBuild.AbilitySeconds"/> (2 s, less on a foreign body), then waits
    /// <see cref="PartsEvolutionRules.ScaleDustCooldownSeconds"/>. Kept where the world is decided.
    /// </summary>
    public sealed class ScaleDustTrigger
    {
        public float CooldownRemaining { get; private set; }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f || CooldownRemaining <= 0f) return;
            CooldownRemaining -= deltaTime;
            if (CooldownRemaining < 0f) CooldownRemaining = 0f;
        }

        /// <summary>
        /// The wearer of <paramref name="build"/> was hit. True when the dust drops, with <paramref name="seconds"/> how
        /// long it slows the attacker; the cooldown then starts.
        /// </summary>
        public bool TryTrigger(PartBuild build, out float seconds)
        {
            seconds = 0f;
            if (build == null || CooldownRemaining > 0f) return false;
            seconds = build.AbilitySeconds(PartAbility.ScaleDust);
            if (!(seconds > 0f)) return false;
            CooldownRemaining = PartsEvolutionRules.ScaleDustCooldownSeconds;
            return true;
        }

        public void Reset() => CooldownRemaining = 0f;
    }
}
