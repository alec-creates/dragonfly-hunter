namespace DragonflyHunter.Core
{
    /// <summary>
    /// A respawn request. <see cref="SpawnProtectionSeconds"/> is the shield just granted, and zero when nothing changed.
    /// </summary>
    public readonly struct ArenaRespawnResult
    {
        public readonly bool Respawned;
        public readonly ulong PlayerId;
        public readonly float SpawnProtectionSeconds;
        public readonly ArenaDeny Deny;

        public ArenaRespawnResult(bool respawned, ulong playerId, float spawnProtectionSeconds, ArenaDeny deny)
        {
            Respawned = respawned;
            PlayerId = playerId;
            SpawnProtectionSeconds = spawnProtectionSeconds;
            Deny = deny;
        }
    }
}
