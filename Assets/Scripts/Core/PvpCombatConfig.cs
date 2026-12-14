using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Strike, size, reward, and assist numbers for one marsh.
    /// Construct with <c>new</c> or <see cref="CreateDefault"/>. The tuning array is copied,
    /// same as <see cref="MarshEcosystemConfig"/>, so a later edit of the caller's buffer cannot change a live marsh.
    /// Share one instance. Each bug keeps its own <see cref="BugCombatant"/>.
    /// </summary>
    public sealed class PvpCombatConfig
    {
        public const float DefaultSpawnProtectionSeconds = 3f;
        public const float DefaultInstarPower = 0.5f;
        public const float DefaultMinDamageMultiplier = 0.4f;
        public const float DefaultMaxDamageMultiplier = 2.25f;
        public const float DefaultBaseEscapeChance = 0.08f;
        public const float DefaultEscapeChancePerDisadvantage = 0.9f;
        public const float DefaultMaxEscapeChance = 0.65f;
        public const float DefaultPlayerHungerFraction = 0.50f;
        public const float DefaultNpcHungerFraction = 0.28f;
        public const int DefaultPlayerKillEcoPoints = 14;
        public const int DefaultNpcKillEcoPoints = 4;
        public const float DefaultAssistWindowSeconds = 8f;
        public const float DefaultAssistMinShare = 0.15f;
        public const float DefaultAssistFraction = 0.35f;

        private readonly SpeciesCombatTuning[] tunings;
        private readonly float spawnProtectionSeconds;
        private readonly float instarPower;
        private readonly float minDamageMultiplier;
        private readonly float maxDamageMultiplier;
        private readonly float baseEscapeChance;
        private readonly float escapeChancePerDisadvantage;
        private readonly float maxEscapeChance;
        private readonly float playerHungerFraction;
        private readonly float npcHungerFraction;
        private readonly int playerKillEcoPoints;
        private readonly int npcKillEcoPoints;
        private readonly float assistWindowSeconds;
        private readonly float assistMinShare;
        private readonly float assistFraction;

        public PvpCombatConfig(SpeciesCombatTuning[] tunings)
            : this(
                tunings,
                DefaultSpawnProtectionSeconds,
                DefaultInstarPower,
                DefaultMinDamageMultiplier,
                DefaultMaxDamageMultiplier,
                DefaultBaseEscapeChance,
                DefaultEscapeChancePerDisadvantage,
                DefaultMaxEscapeChance,
                DefaultPlayerHungerFraction,
                DefaultNpcHungerFraction,
                DefaultPlayerKillEcoPoints,
                DefaultNpcKillEcoPoints,
                DefaultAssistWindowSeconds,
                DefaultAssistMinShare,
                DefaultAssistFraction)
        {
        }

        public PvpCombatConfig(
            SpeciesCombatTuning[] tunings,
            float spawnProtectionSeconds,
            float instarPower,
            float minDamageMultiplier,
            float maxDamageMultiplier,
            float baseEscapeChance,
            float escapeChancePerDisadvantage,
            float maxEscapeChance,
            float playerHungerFraction,
            float npcHungerFraction,
            int playerKillEcoPoints,
            int npcKillEcoPoints,
            float assistWindowSeconds,
            float assistMinShare,
            float assistFraction)
        {
            if (tunings == null) throw new ArgumentNullException(nameof(tunings));
            int count = SpeciesCatalog.Count;
            if (tunings.Length != count)
                throw new ArgumentException("Need one combat tuning per SpeciesId.", nameof(tunings));

            SpeciesCombatTuning[] copy = new SpeciesCombatTuning[count];
            for (int i = 0; i < count; i++)
            {
                SpeciesCombatTuning tuning = tunings[i];
                if (tuning == null)
                    throw new ArgumentException("Combat tuning for " + (SpeciesId)i + " is missing.", nameof(tunings));
                if (tuning.Species != (SpeciesId)i)
                    throw new ArgumentException(
                        "Combat tuning at index " + i + " is for " + tuning.Species + ", not " + (SpeciesId)i + ".",
                        nameof(tunings));
                copy[i] = tuning;
            }

            this.tunings = copy;
            this.spawnProtectionSeconds = RequireNonNegative(nameof(spawnProtectionSeconds), spawnProtectionSeconds);
            this.instarPower = RequireNonNegative(nameof(instarPower), instarPower);
            this.minDamageMultiplier = RequirePositive(nameof(minDamageMultiplier), minDamageMultiplier);
            this.maxDamageMultiplier = RequirePositive(nameof(maxDamageMultiplier), maxDamageMultiplier);
            if (this.maxDamageMultiplier < this.minDamageMultiplier)
                throw new ArgumentException(
                    "Max damage multiplier cannot sit below the minimum.",
                    nameof(maxDamageMultiplier));

            this.baseEscapeChance = RequireRange(nameof(baseEscapeChance), baseEscapeChance, 0f, 1f);
            this.escapeChancePerDisadvantage = RequireNonNegative(
                nameof(escapeChancePerDisadvantage), escapeChancePerDisadvantage);
            this.maxEscapeChance = RequireRange(nameof(maxEscapeChance), maxEscapeChance, 0f, 1f);
            if (this.maxEscapeChance < this.baseEscapeChance)
                throw new ArgumentException(
                    "Max escape chance cannot sit below the chance two equal bugs already have.",
                    nameof(maxEscapeChance));

            this.playerHungerFraction = RequireRange(nameof(playerHungerFraction), playerHungerFraction, 0f, 1f);
            this.npcHungerFraction = RequireRange(nameof(npcHungerFraction), npcHungerFraction, 0f, 1f);
            if (this.playerHungerFraction < this.npcHungerFraction)
                throw new ArgumentException(
                    "Eating a player must fill at least as much hunger as eating an NPC.",
                    nameof(playerHungerFraction));

            if (playerKillEcoPoints < 0)
                throw new ArgumentOutOfRangeException(nameof(playerKillEcoPoints), "Eco-Points cannot be negative.");
            if (npcKillEcoPoints < 0)
                throw new ArgumentOutOfRangeException(nameof(npcKillEcoPoints), "Eco-Points cannot be negative.");
            if (playerKillEcoPoints < npcKillEcoPoints)
                throw new ArgumentException(
                    "A player kill must be worth at least as many Eco-Points as an NPC kill.",
                    nameof(playerKillEcoPoints));

            this.playerKillEcoPoints = playerKillEcoPoints;
            this.npcKillEcoPoints = npcKillEcoPoints;
            this.assistWindowSeconds = RequireNonNegative(nameof(assistWindowSeconds), assistWindowSeconds);
            this.assistMinShare = RequireRange(nameof(assistMinShare), assistMinShare, 0f, 1f);
            this.assistFraction = RequireRange(nameof(assistFraction), assistFraction, 0f, 1f);
        }

        public float SpawnProtectionSeconds => spawnProtectionSeconds;
        public float InstarPower => instarPower;
        public float MinDamageMultiplier => minDamageMultiplier;
        public float MaxDamageMultiplier => maxDamageMultiplier;
        public float BaseEscapeChance => baseEscapeChance;
        public float EscapeChancePerDisadvantage => escapeChancePerDisadvantage;
        public float MaxEscapeChance => maxEscapeChance;
        public float PlayerHungerFraction => playerHungerFraction;
        public float NpcHungerFraction => npcHungerFraction;
        public int PlayerKillEcoPoints => playerKillEcoPoints;
        public int NpcKillEcoPoints => npcKillEcoPoints;
        public float AssistWindowSeconds => assistWindowSeconds;
        public float AssistMinShare => assistMinShare;
        /// <summary>Share of the kill's Eco-Points an assist can pay. 0 turns assists off.</summary>
        public float AssistFraction => assistFraction;

        public SpeciesCombatTuning TuningFor(SpeciesId species)
        {
            if (!TryGetTuning(species, out SpeciesCombatTuning tuning))
                throw new ArgumentOutOfRangeException(nameof(species));
            return tuning;
        }

        public bool TryGetTuning(SpeciesId species, out SpeciesCombatTuning tuning)
        {
            int index = (int)species;
            if ((uint)index >= (uint)tunings.Length)
            {
                tuning = null;
                return false;
            }
            tuning = tunings[index];
            return true;
        }

        /// <summary>A copy with one species replaced. The replacement is checked again, so a bad row still throws.</summary>
        public PvpCombatConfig WithTuning(SpeciesCombatTuning tuning)
        {
            if (tuning == null) throw new ArgumentNullException(nameof(tuning));
            int index = (int)tuning.Species;
            if ((uint)index >= (uint)tunings.Length)
                throw new ArgumentOutOfRangeException(nameof(tuning));

            SpeciesCombatTuning[] next = new SpeciesCombatTuning[tunings.Length];
            for (int i = 0; i < tunings.Length; i++)
                next[i] = tunings[i];
            next[index] = tuning;
            return new PvpCombatConfig(
                next,
                spawnProtectionSeconds,
                instarPower,
                minDamageMultiplier,
                maxDamageMultiplier,
                baseEscapeChance,
                escapeChancePerDisadvantage,
                maxEscapeChance,
                playerHungerFraction,
                npcHungerFraction,
                playerKillEcoPoints,
                npcKillEcoPoints,
                assistWindowSeconds,
                assistMinShare,
                assistFraction);
        }

        public static PvpCombatConfig CreateDefault()
        {
            int count = SpeciesCatalog.Count;
            SpeciesCombatTuning[] built = new SpeciesCombatTuning[count];
            for (int i = 0; i < count; i++)
                built[i] = SpeciesCombatTuning.CreateDefault((SpeciesId)i);
            return new PvpCombatConfig(built);
        }

        private static float RequireFinite(string name, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                throw new ArgumentOutOfRangeException(name, "Value must be finite.");
            return value;
        }

        private static float RequireNonNegative(string name, float value)
        {
            value = RequireFinite(name, value);
            if (value < 0f)
                throw new ArgumentOutOfRangeException(name, "Value cannot be negative.");
            return value;
        }

        private static float RequirePositive(string name, float value)
        {
            value = RequireFinite(name, value);
            if (value <= 0f)
                throw new ArgumentOutOfRangeException(name, "Value must be positive.");
            return value;
        }

        private static float RequireRange(string name, float value, float min, float max)
        {
            value = RequireFinite(name, value);
            if (value < min || value > max)
                throw new ArgumentOutOfRangeException(name, "Value must be between " + min + " and " + max + ".");
            return value;
        }
    }
}
