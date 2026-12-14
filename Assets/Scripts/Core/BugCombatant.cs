using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// One bug at the moment the server resolves a strike or advances a tick.
    /// A readonly copy: <see cref="Tick"/>, <see cref="TryDodge"/>, and the apply methods return the next value.
    /// Id 0 is a legal id, matching <see cref="NearbyBugSnapshot"/>, but two live bugs must not share an id
    /// or a strike reads as hitting yourself. Lineage 0 is unaffiliated. A shared non-zero lineage is family.
    /// Build wild states with the constructor (bad packets are rejected by <see cref="PvpStrikeRules"/>).
    /// <see cref="Hatch"/> is the clean spawn.
    /// </summary>
    public readonly struct BugCombatant
    {
        public readonly int Id;
        public readonly int LineageId;
        public readonly SpeciesId Species;
        public readonly LifeStageId Stage;
        public readonly int Instar;
        public readonly float Vitality;
        public readonly bool IsPlayer;
        public readonly bool IsAlive;
        public readonly bool AmbushReady;
        public readonly bool IsFleeing;
        public readonly bool AbsorbsIncoming;
        public readonly float StrikeCooldownRemaining;
        public readonly float SpawnProtectionRemaining;
        public readonly float EvasionRemaining;
        public readonly float DodgeCooldownRemaining;
        public readonly float FleeStamina;

        public BugCombatant(
            int id,
            int lineageId,
            SpeciesId species,
            LifeStageId stage,
            int instar,
            float vitality,
            bool isPlayer,
            bool isAlive,
            bool ambushReady,
            bool isFleeing,
            bool absorbsIncoming,
            float strikeCooldownRemaining,
            float spawnProtectionRemaining,
            float evasionRemaining,
            float dodgeCooldownRemaining,
            float fleeStamina)
        {
            Id = id;
            LineageId = lineageId;
            Species = species;
            Stage = stage;
            Instar = instar;
            Vitality = vitality;
            IsPlayer = isPlayer;
            IsAlive = isAlive;
            AmbushReady = ambushReady;
            IsFleeing = isFleeing;
            AbsorbsIncoming = absorbsIncoming;
            StrikeCooldownRemaining = strikeCooldownRemaining;
            SpawnProtectionRemaining = spawnProtectionRemaining;
            EvasionRemaining = evasionRemaining;
            DodgeCooldownRemaining = dodgeCooldownRemaining;
            FleeStamina = fleeStamina;
        }

        /// <summary>
        /// A new life: full vitality for the stage, full flee stamina, and the config's hatch protection.
        /// Protection blocks both incoming and outgoing damage until it ticks off.
        /// </summary>
        public static BugCombatant Hatch(
            int id,
            int lineageId,
            SpeciesId species,
            LifeStageId stage,
            bool isPlayer,
            PvpCombatConfig config,
            int instar = 0)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (id < 0) throw new ArgumentOutOfRangeException(nameof(id), "Bug ids cannot be negative.");
            if (lineageId < 0) throw new ArgumentOutOfRangeException(nameof(lineageId), "Lineage ids cannot be negative.");
            if (instar < 0) throw new ArgumentOutOfRangeException(nameof(instar), "Instar cannot be negative.");
            if (!config.TryGetTuning(species, out SpeciesCombatTuning tuning))
                throw new ArgumentOutOfRangeException(nameof(species), "Unknown species.");
            if (!tuning.TryGetStage(stage, out StageCombatTuning stats))
                throw new ArgumentOutOfRangeException(nameof(stage), "This species has no combat row for " + stage + ".");

            return new BugCombatant(
                id,
                lineageId,
                species,
                stage,
                instar,
                stats.MaxVitality,
                isPlayer,
                true,
                false,
                false,
                false,
                0f,
                config.SpawnProtectionSeconds,
                0f,
                0f,
                tuning.Counterplay.MaxFleeStamina);
        }

        /// <summary>
        /// Advances cooldowns and stamina. A non-finite or negative delta leaves the bug unchanged
        /// so a bad tick cannot open a protected target. A dead bug does not regen.
        /// Non-finite timers are repaired to zero, which is how a corrupt cooldown stops being permanent.
        /// Flee stamina does not regen while <see cref="IsFleeing"/> is set, including after the bar hits zero.
        /// </summary>
        public BugCombatant Tick(float deltaTime, PvpCombatConfig config)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (!IsAlive) return this;
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f) return this;
            if (!config.TryGetTuning(Species, out SpeciesCombatTuning tuning)) return this;

            PreyCounterplayTuning counterplay = tuning.Counterplay;
            float stamina = FiniteOrZero(FleeStamina);
            float max = counterplay.MaxFleeStamina;
            if (max <= 0f)
            {
                stamina = 0f;
            }
            else if (IsFleeing)
            {
                stamina -= counterplay.FleeDrainPerSecond * deltaTime;
                if (stamina < 0f) stamina = 0f;
            }
            else
            {
                stamina += counterplay.FleeRegenPerSecond * deltaTime;
                if (stamina > max) stamina = max;
            }

            return Copy(
                Vitality,
                IsAlive,
                AmbushReady,
                IsFleeing,
                AbsorbsIncoming,
                Decay(StrikeCooldownRemaining, deltaTime),
                Decay(SpawnProtectionRemaining, deltaTime),
                Decay(EvasionRemaining, deltaTime),
                Decay(DodgeCooldownRemaining, deltaTime),
                stamina,
                Stage,
                Instar);
        }

        /// <summary>
        /// Starts the evasion window if this species can dodge, the window is idle, and stamina covers the cost.
        /// Fails closed on a dead bug or an unknown species.
        /// </summary>
        public bool TryDodge(PvpCombatConfig config, out BugCombatant dodged)
        {
            dodged = this;
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (!IsAlive || !(Vitality > 0f)) return false;
            if (!config.TryGetTuning(Species, out SpeciesCombatTuning tuning)) return false;

            PreyCounterplayTuning counterplay = tuning.Counterplay;
            if (counterplay.DodgeWindowSeconds <= 0f) return false;
            // Exact zero only. NaN and a leftover window both fail the check, so a corrupt timer cannot dodge.
            if (EvasionRemaining != 0f || DodgeCooldownRemaining != 0f) return false;
            if (float.IsNaN(FleeStamina) || FleeStamina < counterplay.DodgeStaminaCost) return false;

            dodged = Copy(
                Vitality,
                IsAlive,
                AmbushReady,
                IsFleeing,
                AbsorbsIncoming,
                FiniteOrZero(StrikeCooldownRemaining),
                FiniteOrZero(SpawnProtectionRemaining),
                counterplay.DodgeWindowSeconds,
                counterplay.DodgeCooldownSeconds,
                FleeStamina - counterplay.DodgeStaminaCost,
                Stage,
                Instar);
            return true;
        }

        /// <summary>
        /// Moves along this species' life path. Vitality is left alone; a molt is not a free heal
        /// unless the host writes a new vitality itself.
        /// </summary>
        public bool TryGrow(LifeStageId stage, int instar, out BugCombatant grown)
        {
            grown = this;
            if (!IsAlive || instar < 0) return false;
            if (!SpeciesCatalog.HasLifeStage(Species, stage)) return false;
            grown = Copy(
                Vitality,
                IsAlive,
                AmbushReady,
                IsFleeing,
                AbsorbsIncoming,
                StrikeCooldownRemaining,
                SpawnProtectionRemaining,
                EvasionRemaining,
                DodgeCooldownRemaining,
                FleeStamina,
                stage,
                instar);
            return true;
        }

        public BugCombatant ApplyAttacker(in BugStrikeResult result)
        {
            if (!result.Committed) return this;
            float cooldown = result.AttackerCooldown;
            if (float.IsNaN(cooldown) || cooldown < 0f) cooldown = 0f;
            return Copy(
                Vitality, IsAlive, AmbushReady, IsFleeing, AbsorbsIncoming,
                cooldown, SpawnProtectionRemaining, EvasionRemaining, DodgeCooldownRemaining, FleeStamina,
                Stage, Instar);
        }

        public BugCombatant ApplyDefender(in BugStrikeResult result)
        {
            if (!result.UpdatesVitality) return this;
            float vitality = result.DefenderVitality;
            if (float.IsNaN(vitality) || float.IsInfinity(vitality) || vitality < 0f) vitality = 0f;
            bool alive = !result.Eaten && vitality > 0f;
            return Copy(
                vitality, alive, AmbushReady, IsFleeing, AbsorbsIncoming,
                StrikeCooldownRemaining, SpawnProtectionRemaining, EvasionRemaining, DodgeCooldownRemaining, FleeStamina,
                Stage, Instar);
        }

        public BugCombatant WithFleeing(bool isFleeing) =>
            Copy(Vitality, IsAlive, AmbushReady, isFleeing, AbsorbsIncoming,
                StrikeCooldownRemaining, SpawnProtectionRemaining, EvasionRemaining, DodgeCooldownRemaining, FleeStamina,
                Stage, Instar);

        public BugCombatant WithAmbushReady(bool ambushReady) =>
            Copy(Vitality, IsAlive, ambushReady, IsFleeing, AbsorbsIncoming,
                StrikeCooldownRemaining, SpawnProtectionRemaining, EvasionRemaining, DodgeCooldownRemaining, FleeStamina,
                Stage, Instar);

        public BugCombatant WithAbsorbsIncoming(bool absorbsIncoming) =>
            Copy(Vitality, IsAlive, AmbushReady, IsFleeing, absorbsIncoming,
                StrikeCooldownRemaining, SpawnProtectionRemaining, EvasionRemaining, DodgeCooldownRemaining, FleeStamina,
                Stage, Instar);

        public BugCombatant WithSpawnProtection(float seconds) =>
            Copy(Vitality, IsAlive, AmbushReady, IsFleeing, AbsorbsIncoming,
                StrikeCooldownRemaining, seconds, EvasionRemaining, DodgeCooldownRemaining, FleeStamina,
                Stage, Instar);

        public BugCombatant WithStrikeCooldown(float seconds) =>
            Copy(Vitality, IsAlive, AmbushReady, IsFleeing, AbsorbsIncoming,
                seconds, SpawnProtectionRemaining, EvasionRemaining, DodgeCooldownRemaining, FleeStamina,
                Stage, Instar);

        public BugCombatant WithFleeStamina(float stamina) =>
            Copy(Vitality, IsAlive, AmbushReady, IsFleeing, AbsorbsIncoming,
                StrikeCooldownRemaining, SpawnProtectionRemaining, EvasionRemaining, DodgeCooldownRemaining, stamina,
                Stage, Instar);

        public BugCombatant WithVitality(float vitality) =>
            Copy(vitality, IsAlive, AmbushReady, IsFleeing, AbsorbsIncoming,
                StrikeCooldownRemaining, SpawnProtectionRemaining, EvasionRemaining, DodgeCooldownRemaining, FleeStamina,
                Stage, Instar);

        public BugCombatant WithAlive(bool isAlive) =>
            Copy(Vitality, isAlive, AmbushReady, IsFleeing, AbsorbsIncoming,
                StrikeCooldownRemaining, SpawnProtectionRemaining, EvasionRemaining, DodgeCooldownRemaining, FleeStamina,
                Stage, Instar);

        private BugCombatant Copy(
            float vitality,
            bool isAlive,
            bool ambushReady,
            bool isFleeing,
            bool absorbsIncoming,
            float strikeCooldownRemaining,
            float spawnProtectionRemaining,
            float evasionRemaining,
            float dodgeCooldownRemaining,
            float fleeStamina,
            LifeStageId stage,
            int instar)
        {
            return new BugCombatant(
                Id,
                LineageId,
                Species,
                stage,
                instar,
                vitality,
                IsPlayer,
                isAlive,
                ambushReady,
                isFleeing,
                absorbsIncoming,
                strikeCooldownRemaining,
                spawnProtectionRemaining,
                evasionRemaining,
                dodgeCooldownRemaining,
                fleeStamina);
        }

        private static float Decay(float remaining, float deltaTime)
        {
            if (float.IsNaN(remaining) || float.IsInfinity(remaining) || remaining <= 0f) return 0f;
            remaining -= deltaTime;
            return remaining > 0f ? remaining : 0f;
        }

        private static float FiniteOrZero(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value < 0f) return 0f;
            return value;
        }
    }
}
