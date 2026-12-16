using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Builds the PvP combat config for a marsh or arena that has a mantis in it. In <see cref="FoodChain"/> a mantis
    /// (rank 30) hunts dragonflies and moths, but nothing hunts a mantis, and <see cref="PvpStrikeRules.IsLegalMatchup"/>
    /// only lets a non-hunter bite a bug that hunts it when its tuning sets <see cref="SpeciesCombatTuning.BitesBack"/>.
    /// So the dragonfly and the moth get <c>BitesBack</c> (a dragonfly keeps its cannibalism and its other numbers), and
    /// the mantis row takes the tuned adult numbers while still not eating its own kind. Pure and non-mutating: the input
    /// config is untouched. A moth's bite damage still comes from the config's moth row (the marsh's combat profile gives it
    /// one; the default moth row deals none).
    /// </summary>
    public static class MantisArenaRules
    {
        public static PvpCombatConfig Apply(PvpCombatConfig config, MantisTuning tuning)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (tuning == null) throw new ArgumentNullException(nameof(tuning));

            PvpCombatConfig next = config;
            next = next.WithTuning(WithBitesBack(next.TuningFor(SpeciesId.Dragonfly)));
            next = next.WithTuning(WithBitesBack(next.TuningFor(SpeciesId.Moth)));
            next = next.WithTuning(WithMantisAdult(next.TuningFor(SpeciesId.PrayingMantis), tuning.Arena));
            return next;
        }

        /// <summary>
        /// Landed bites needed for <paramref name="attacker"/> to empty <paramref name="defender"/> at full damage, using
        /// <see cref="PvpStrikeRules.LandedDamage"/>. -1 when a bite does no damage. Ignores dodges, escapes and cooldown.
        /// </summary>
        public static int HitsToKill(PvpCombatConfig config, in BugCombatant attacker, in BugCombatant defender)
        {
            float damage = PvpStrikeRules.LandedDamage(config, attacker, defender);
            if (!(damage > 0f)) return -1;
            return (int)Math.Ceiling(defender.Vitality / damage);
        }

        /// <summary>
        /// Seconds between the first and the last bite of <see cref="HitsToKill"/> at the attacker's strike cooldown,
        /// or -1 when it cannot kill. The first bite lands at time zero.
        /// </summary>
        public static float SecondsToKill(PvpCombatConfig config, in BugCombatant attacker, in BugCombatant defender)
        {
            int hits = HitsToKill(config, attacker, defender);
            if (hits < 0) return -1f;
            if (!config.TryGetTuning(attacker.Species, out SpeciesCombatTuning tuning)
                || !tuning.TryGetStage(attacker.Stage, out StageCombatTuning stage))
                return -1f;
            return (hits - 1) * stage.StrikeCooldown;
        }

        private static SpeciesCombatTuning WithBitesBack(SpeciesCombatTuning source) =>
            Rebuild(source, source.AllowsCannibalism, true, null);

        private static SpeciesCombatTuning WithMantisAdult(SpeciesCombatTuning source, MantisArenaTuning arena) =>
            Rebuild(source, false, source.BitesBack, arena);

        private static SpeciesCombatTuning Rebuild(
            SpeciesCombatTuning source, bool allowsCannibalism, bool bitesBack, MantisArenaTuning? arena)
        {
            LifeStageId[] path = SpeciesCatalog.Get(source.Species).LifeStages;
            var stages = new StageCombatTuning[path.Length];
            for (int i = 0; i < path.Length; i++)
            {
                source.TryGetStage(path[i], out StageCombatTuning row);
                stages[i] = arena.HasValue && path[i] == LifeStageId.Adult
                    ? new StageCombatTuning(
                        LifeStageId.Adult, arena.Value.AdultVitality, arena.Value.BiteDamage,
                        arena.Value.BiteCooldown, arena.Value.BiteRange, arena.Value.AdultSize)
                    : row;
            }
            return new SpeciesCombatTuning(source.Species, allowsCannibalism, stages, source.Counterplay, bitesBack);
        }
    }
}
