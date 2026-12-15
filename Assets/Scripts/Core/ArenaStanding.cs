namespace DragonflyHunter.Core
{
    /// <summary>
    /// One row of the arena scoreboard, or the snapshot <see cref="ArenaMatch.TryGetPlayer"/> returns.
    /// <see cref="TimeUntilRespawn"/> is zero while the player is alive.
    /// <see cref="SpawnProtectionRemaining"/> is zero while they are dead.
    /// </summary>
    public readonly struct ArenaStanding
    {
        public readonly ulong PlayerId;
        public readonly SpeciesId Species;
        public readonly int Kills;
        public readonly int Deaths;
        public readonly bool IsAlive;
        public readonly float TimeUntilRespawn;
        public readonly float SpawnProtectionRemaining;

        public ArenaStanding(
            ulong playerId,
            SpeciesId species,
            int kills,
            int deaths,
            bool isAlive,
            float timeUntilRespawn,
            float spawnProtectionRemaining)
        {
            PlayerId = playerId;
            Species = species;
            Kills = kills;
            Deaths = deaths;
            IsAlive = isAlive;
            TimeUntilRespawn = timeUntilRespawn;
            SpawnProtectionRemaining = spawnProtectionRemaining;
        }
    }
}
