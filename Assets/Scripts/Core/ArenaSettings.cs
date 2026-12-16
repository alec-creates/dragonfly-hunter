using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Knobs for one arena match: best of five rounds, on <see cref="DefaultBuildMode"/> (Presets) unless the host switches. Each round is elimination (no respawns), with a
    /// time limit settled by <see cref="TimeoutRule"/>. In the Draft, between rounds a short pick phase offers each player a few
    /// special parts; players who lost the round get <see cref="CatchUpOfferCount"/> instead of <see cref="OfferCount"/>.
    /// <see cref="ArenaMatch"/> copies these at construction, so a later edit does not retune a live match.
    /// Unity deserialization does not run the checking constructor; the match calls <see cref="Validate"/>.
    /// The round-start shield is shorter than <see cref="PvpCombatConfig.DefaultSpawnProtectionSeconds"/> on purpose:
    /// that constant is a marsh hatch, and the arena shield only covers the spawn.
    /// <see cref="BuildMode"/> is where the match starts; the host can still switch it in the lobby.
    /// </summary>
    [Serializable]
    public sealed class ArenaSettings
    {
        public const int DefaultRoundsToWin = 3;
        public const float DefaultRoundTimeSeconds = 90f;
        public const float DefaultPickSeconds = 15f;
        public const float DefaultRoundResultSeconds = 4f;
        public const float DefaultSpawnProtectionSeconds = 2f;
        public const int DefaultOfferCount = 3;
        public const int DefaultCatchUpOfferCount = 4;
        /// <summary>Draws do not count toward a win, so this stops a match of draws from running forever.</summary>
        public const int DefaultMaxRounds = 9;
        /// <summary>
        /// Friends start on fixed presets (docs/design/parts-evolution.md: "Default the Arena to Presets or Normalized").
        /// The host can switch to Normalized or the Draft in the lobby.
        /// </summary>
        public const ArenaBuildMode DefaultBuildMode = ArenaBuildMode.Presets;

        [SerializeField] private int roundsToWin = DefaultRoundsToWin;
        [SerializeField] private float roundTimeSeconds = DefaultRoundTimeSeconds;
        [SerializeField] private float pickSeconds = DefaultPickSeconds;
        [SerializeField] private float roundResultSeconds = DefaultRoundResultSeconds;
        [SerializeField] private float spawnProtectionSeconds = DefaultSpawnProtectionSeconds;
        [SerializeField] private int offerCount = DefaultOfferCount;
        [SerializeField] private int catchUpOfferCount = DefaultCatchUpOfferCount;
        [SerializeField] private int maxRounds = DefaultMaxRounds;
        [SerializeField] private ArenaTimeoutRule timeoutRule = ArenaTimeoutRule.HighestHealth;
        [SerializeField] private ArenaBuildMode buildMode = DefaultBuildMode;

        /// <summary>Unity serialization. Field initializers are the defaults.</summary>
        public ArenaSettings()
        {
        }

        public ArenaSettings(
            int roundsToWin,
            float roundTimeSeconds,
            float pickSeconds,
            float roundResultSeconds,
            float spawnProtectionSeconds,
            int offerCount,
            int catchUpOfferCount,
            int maxRounds,
            ArenaTimeoutRule timeoutRule,
            ArenaBuildMode buildMode = DefaultBuildMode)
        {
            this.roundsToWin = roundsToWin;
            this.roundTimeSeconds = roundTimeSeconds;
            this.pickSeconds = pickSeconds;
            this.roundResultSeconds = roundResultSeconds;
            this.spawnProtectionSeconds = spawnProtectionSeconds;
            this.offerCount = offerCount;
            this.catchUpOfferCount = catchUpOfferCount;
            this.maxRounds = maxRounds;
            this.timeoutRule = timeoutRule;
            this.buildMode = buildMode;
            Validate();
        }

        /// <summary>Round wins that take the match (3 is best of five).</summary>
        public int RoundsToWin => roundsToWin;
        public float RoundTimeSeconds => roundTimeSeconds;
        public float PickSeconds => pickSeconds;
        /// <summary>How long the round results card stays up before the pick phase.</summary>
        public float RoundResultSeconds => roundResultSeconds;
        /// <summary>Shield every bug gets when a round starts.</summary>
        public float SpawnProtectionSeconds => spawnProtectionSeconds;
        public int OfferCount => offerCount;
        /// <summary>Offers for a player who lost the round just played.</summary>
        public int CatchUpOfferCount => catchUpOfferCount;
        public int MaxRounds => maxRounds;
        public ArenaTimeoutRule TimeoutRule => timeoutRule;
        /// <summary>How players get their parts when the match is created.</summary>
        public ArenaBuildMode BuildMode => buildMode;

        public void Validate()
        {
            if (roundsToWin < 1)
                throw new ArgumentOutOfRangeException(nameof(roundsToWin), "Rounds to win must be at least 1.");
            RequirePositive(nameof(roundTimeSeconds), roundTimeSeconds);
            RequireNonNegative(nameof(pickSeconds), pickSeconds);
            RequireNonNegative(nameof(roundResultSeconds), roundResultSeconds);
            RequireNonNegative(nameof(spawnProtectionSeconds), spawnProtectionSeconds);
            if (offerCount < 1)
                throw new ArgumentOutOfRangeException(nameof(offerCount), "Offer count must be at least 1.");
            if (catchUpOfferCount < offerCount)
                throw new ArgumentOutOfRangeException(nameof(catchUpOfferCount), "Catch-up offers cannot be fewer than normal offers.");
            if (maxRounds < roundsToWin)
                throw new ArgumentOutOfRangeException(nameof(maxRounds), "Max rounds must let a player reach the rounds to win.");
            if (!Enum.IsDefined(typeof(ArenaTimeoutRule), timeoutRule))
                throw new ArgumentOutOfRangeException(nameof(timeoutRule), "Unknown timeout rule.");
            if (!Enum.IsDefined(typeof(ArenaBuildMode), buildMode))
                throw new ArgumentOutOfRangeException(nameof(buildMode), "Unknown build mode.");
        }

        private static void RequirePositive(string name, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f)
                throw new ArgumentOutOfRangeException(name, "Value must be a positive finite number.");
        }

        private static void RequireNonNegative(string name, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || value < 0f)
                throw new ArgumentOutOfRangeException(name, "Value must be a non-negative finite number.");
        }
    }
}
