namespace DragonflyHunter.Core
{
    /// <summary>
    /// One row of the arena scoreboard, or the snapshot <see cref="ArenaMatch.TryGetPlayer"/> returns.
    /// <see cref="IsAlive"/> is false for a bug eliminated this round (and for a player who joined mid-round).
    /// <see cref="HealthFraction"/> is the last value the host reported, 1 until then.
    /// <see cref="HasPicked"/> is only meaningful during <see cref="ArenaPhase.Picking"/>.
    /// </summary>
    public readonly struct ArenaStanding
    {
        public readonly ulong PlayerId;
        public readonly SpeciesId Species;
        public readonly int RoundWins;
        public readonly int Kills;
        public readonly int Deaths;
        public readonly bool IsAlive;
        public readonly float HealthFraction;
        public readonly float SpawnProtectionRemaining;
        public readonly bool HasPicked;
        /// <summary>True when this player did not win the last round, which earns catch-up offers.</summary>
        public readonly bool LostLastRound;

        public ArenaStanding(
            ulong playerId,
            SpeciesId species,
            int roundWins,
            int kills,
            int deaths,
            bool isAlive,
            float healthFraction,
            float spawnProtectionRemaining,
            bool hasPicked,
            bool lostLastRound)
        {
            PlayerId = playerId;
            Species = species;
            RoundWins = roundWins;
            Kills = kills;
            Deaths = deaths;
            IsAlive = isAlive;
            HealthFraction = healthFraction;
            SpawnProtectionRemaining = spawnProtectionRemaining;
            HasPicked = hasPicked;
            LostLastRound = lostLastRound;
        }
    }
}
