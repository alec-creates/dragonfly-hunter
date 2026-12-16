using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Resolves one server-authoritative bite between two bugs. Players and NPCs use the same function.
    /// Cross-species legality is <see cref="FoodChain"/>. Same-species legality is
    /// <see cref="SpeciesCombatTuning.AllowsCannibalism"/> (dragonflies). A mantis still needs
    /// <see cref="FoodChain.RequiresAmbush"/>, and nothing here lets a dragonfly damage a mantis.
    /// The host passes <paramref name="roll"/> in [0, 1]. The rules do not draw their own number,
    /// so a replay can feed the same roll and get the same bite. Escape happens when the roll is strictly below
    /// <see cref="EscapeChance"/>. Equal bugs only have the small base chance; a smaller defender's chance grows
    /// with how badly they are outsized, and then clamps, so a nymph can slip an adult without winning the trade.
    /// Call <see cref="BugCombatant.Tick"/> before <see cref="Resolve"/> on a packet-driven state.
    /// Null config is a host bug and throws. A bad packet returns <see cref="StrikeOutcome.Invalid"/> and changes nothing.
    /// </summary>
    public static class PvpStrikeRules
    {
        public static BugStrikeResult Resolve(
            in BugCombatant attacker,
            in BugCombatant defender,
            float distance,
            float roll,
            PvpCombatConfig config) =>
            Resolve(attacker, defender, distance, roll, config, PartStrikeScale.None);

        /// <summary>
        /// The same bite with the attacker's parts applied: <paramref name="parts"/> stretches the strike range and
        /// multiplies the damage of a landed bite (before it is capped at the defender's vitality).
        /// </summary>
        public static BugStrikeResult Resolve(
            in BugCombatant attacker,
            in BugCombatant defender,
            float distance,
            float roll,
            PvpCombatConfig config,
            PartStrikeScale parts)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (InvalidIdentity(attacker) || InvalidIdentity(defender))
                return Reject(StrikeOutcome.Invalid);
            if (float.IsNaN(distance) || float.IsInfinity(distance))
                return Reject(StrikeOutcome.Invalid);
            if (float.IsNaN(roll) || float.IsInfinity(roll) || roll < 0f || roll > 1f)
                return Reject(StrikeOutcome.Invalid);
            if (distance < 0f) distance = 0f;

            if (TryGetParticipationBlock(attacker, defender, out StrikeOutcome block))
                return Reject(block);
            if (attacker.LineageId != 0 && attacker.LineageId == defender.LineageId)
                return Reject(StrikeOutcome.LineageImmune);
            if (!IsLegalMatchup(attacker.Species, defender.Species, config))
                return Reject(StrikeOutcome.IllegalMatchup);

            if (!config.TryGetTuning(attacker.Species, out SpeciesCombatTuning attackerTuning)
                || !attackerTuning.TryGetStage(attacker.Stage, out StageCombatTuning stage))
                return Reject(StrikeOutcome.Invalid);

            // default(PartStrikeScale) is all zeros: read it as no change.
            float reachScale = parts.Reach > 0f ? parts.Reach : 1f;
            float damageScale = parts.Damage > 0f ? parts.Damage : 1f;
            if (distance > stage.StrikeRange * reachScale)
                return Reject(StrikeOutcome.OutOfRange);
            if (attacker.StrikeCooldownRemaining > 0f)
                return Reject(StrikeOutcome.OnCooldown);
            if (FoodChain.RequiresAmbush(attacker.Species) && !attacker.AmbushReady)
                return Reject(StrikeOutcome.AmbushRequired);

            float cooldown = stage.StrikeCooldown;
            if (defender.EvasionRemaining > 0f)
                return Swing(StrikeOutcome.Evaded, 0f, defender.Vitality, cooldown, false, default);

            float escape = EscapeChance(config, attacker, defender);
            if (escape > 0f && roll < escape)
                return Swing(StrikeOutcome.Escaped, 0f, defender.Vitality, cooldown, false, default);

            // A plate eats the whole strike, same as chitin in PredationRules. Dodge and escape are checked
            // first so a slip does not spend the plate; the host decrements a charge only on Absorbed.
            if (defender.AbsorbsIncoming)
                return Swing(StrikeOutcome.Absorbed, 0f, defender.Vitality, cooldown, false, default);

            float damage = LandedDamage(config, attacker, defender) * damageScale;
            if (!(damage > 0f) || float.IsNaN(damage) || float.IsInfinity(damage))
                return Reject(StrikeOutcome.IllegalMatchup);
            if (damage > defender.Vitality) damage = defender.Vitality;

            float next = defender.Vitality - damage;
            if (next <= 0f)
            {
                bool player = defender.IsPlayer;
                float hunger = player ? config.PlayerHungerFraction : config.NpcHungerFraction;
                int eco = player ? config.PlayerKillEcoPoints : config.NpcKillEcoPoints;
                KillReward reward = new KillReward(true, hunger, eco, player);
                return Swing(StrikeOutcome.Eaten, damage, 0f, cooldown, true, reward);
            }

            return Swing(StrikeOutcome.Hit, damage, next, cooldown, true, default);
        }

        /// <summary>
        /// Life and spawn-protection gate, before food chain, range, and damage.
        /// Returns true when the bite must not deal damage, with <paramref name="block"/> set to
        /// <see cref="StrikeOutcome.Self"/>, a dead bug, or spawn protection.
        /// Returns false when both bugs are living, distinct, and out of protection; <paramref name="block"/> is then
        /// <see cref="StrikeOutcome.Invalid"/> and the caller still has to apply the food chain.
        /// Arena scoring uses this so a shielded or dead player is rejected the same way a marsh bite is.
        /// Identity checks (unknown species, corrupt timers) stay in <see cref="Resolve"/>.
        /// </summary>
        public static bool TryGetParticipationBlock(
            in BugCombatant attacker,
            in BugCombatant defender,
            out StrikeOutcome block)
        {
            if (attacker.Id == defender.Id)
            {
                block = StrikeOutcome.Self;
                return true;
            }

            if (!attacker.IsAlive || attacker.Vitality <= 0f)
            {
                block = StrikeOutcome.AttackerDead;
                return true;
            }

            if (!defender.IsAlive || defender.Vitality <= 0f)
            {
                block = StrikeOutcome.DefenderDead;
                return true;
            }

            if (attacker.SpawnProtectionRemaining > 0f)
            {
                block = StrikeOutcome.AttackerProtected;
                return true;
            }

            if (defender.SpawnProtectionRemaining > 0f)
            {
                block = StrikeOutcome.DefenderProtected;
                return true;
            }

            block = StrikeOutcome.Invalid;
            return false;
        }

        /// <summary>
        /// Species relation only. Spawn protection, lineage, range, and ambush are per strike.
        /// A dragonfly may bite another dragonfly. A mantis may bite what the chain allows. A moth may bite nobody,
        /// unless its tuning <see cref="SpeciesCombatTuning.BitesBack"/>: then it may bite what hunts it.
        /// </summary>
        public static bool IsLegalMatchup(SpeciesId attacker, SpeciesId defender, PvpCombatConfig config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (!config.TryGetTuning(attacker, out SpeciesCombatTuning tuning)) return false;
            if (SpeciesCatalog.Get(defender) == null) return false;
            if (attacker == defender) return tuning.AllowsCannibalism;
            if (FoodChain.CanPreyOn(attacker, defender)) return true;
            return tuning.BitesBack && FoodChain.CanPreyOn(defender, attacker);
        }

        public static bool TryGetMaxVitality(
            PvpCombatConfig config,
            SpeciesId species,
            LifeStageId stage,
            out float vitality)
        {
            vitality = 0f;
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (!config.TryGetTuning(species, out SpeciesCombatTuning tuning)) return false;
            if (!tuning.TryGetStage(stage, out StageCombatTuning stats)) return false;
            vitality = stats.MaxVitality;
            return true;
        }

        /// <summary>Stage size plus instar. Zero when the bug has no combat row or a negative instar.</summary>
        public static float SizePower(PvpCombatConfig config, in BugCombatant bug)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (bug.Instar < 0) return 0f;
            if (!config.TryGetTuning(bug.Species, out SpeciesCombatTuning tuning)) return 0f;
            if (!tuning.TryGetStage(bug.Stage, out StageCombatTuning stage)) return 0f;
            float power = stage.SizePower + bug.Instar * config.InstarPower;
            if (float.IsNaN(power) || float.IsInfinity(power) || power <= 0f) return 0f;
            return power;
        }

        /// <summary>
        /// Chance the defender slips this bite, before the roll. Fleeing with stamina left adds that species' bonus,
        /// then the result clamps to <see cref="PvpCombatConfig.MaxEscapeChance"/>.
        /// Ignores protection and dodge; <see cref="Resolve"/> is what decides the bite.
        /// </summary>
        public static float EscapeChance(PvpCombatConfig config, in BugCombatant attacker, in BugCombatant defender)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            float attackerPower = SizePower(config, attacker);
            float defenderPower = SizePower(config, defender);
            if (!(attackerPower > 0f) || !(defenderPower > 0f)) return 0f;

            float chance = config.BaseEscapeChance;
            if (defenderPower < attackerPower)
            {
                float disadvantage = (attackerPower - defenderPower) / attackerPower;
                chance += disadvantage * config.EscapeChancePerDisadvantage;
            }

            if (defender.IsFleeing && defender.FleeStamina > 0f
                && config.TryGetTuning(defender.Species, out SpeciesCombatTuning tuning))
                chance += tuning.Counterplay.FleeEscapeBonus;

            if (chance < 0f || float.IsNaN(chance)) return 0f;
            if (chance > config.MaxEscapeChance) return config.MaxEscapeChance;
            return chance;
        }

        /// <summary>
        /// Damage if the bite connects, after size and flee reduction, before vitality is clamped.
        /// Does not look at food chain, cooldown, dodge, or the roll.
        /// </summary>
        public static float LandedDamage(PvpCombatConfig config, in BugCombatant attacker, in BugCombatant defender)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            float attackerPower = SizePower(config, attacker);
            float defenderPower = SizePower(config, defender);
            if (!(attackerPower > 0f) || !(defenderPower > 0f)) return 0f;
            if (!config.TryGetTuning(attacker.Species, out SpeciesCombatTuning attackerTuning)) return 0f;
            if (!attackerTuning.TryGetStage(attacker.Stage, out StageCombatTuning stage)) return 0f;
            if (!(stage.AttackDamage > 0f)) return 0f;

            float ratio = attackerPower / defenderPower;
            if (ratio < config.MinDamageMultiplier) ratio = config.MinDamageMultiplier;
            if (ratio > config.MaxDamageMultiplier) ratio = config.MaxDamageMultiplier;

            float damage = stage.AttackDamage * ratio;
            if (defender.IsFleeing && defender.FleeStamina > 0f
                && config.TryGetTuning(defender.Species, out SpeciesCombatTuning defenderTuning))
                damage *= defenderTuning.Counterplay.FleeDamageMultiplier;

            if (float.IsNaN(damage) || float.IsInfinity(damage) || damage < 0f) return 0f;
            return damage;
        }

        private static bool InvalidIdentity(in BugCombatant bug)
        {
            if (bug.Id < 0 || bug.LineageId < 0 || bug.Instar < 0) return true;
            if (SpeciesCatalog.Get(bug.Species) == null) return true;
            if (!SpeciesCatalog.HasLifeStage(bug.Species, bug.Stage)) return true;
            if (Bad(bug.Vitality) || Bad(bug.StrikeCooldownRemaining) || Bad(bug.SpawnProtectionRemaining))
                return true;
            if (Bad(bug.EvasionRemaining) || Bad(bug.DodgeCooldownRemaining) || Bad(bug.FleeStamina))
                return true;
            return false;
        }

        private static bool Bad(float value)
        {
            return float.IsNaN(value) || float.IsInfinity(value) || value < 0f;
        }

        private static BugStrikeResult Reject(StrikeOutcome outcome)
        {
            return new BugStrikeResult(outcome, 0f, 0f, 0f, false, false, default);
        }

        private static BugStrikeResult Swing(
            StrikeOutcome outcome,
            float damage,
            float vitality,
            float cooldown,
            bool updatesVitality,
            KillReward reward)
        {
            return new BugStrikeResult(outcome, damage, vitality, cooldown, true, updatesVitality, reward);
        }
    }
}
