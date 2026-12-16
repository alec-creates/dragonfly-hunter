namespace DragonflyHunter.Core
{
    /// <summary>What a territorial / food-chain NPC is doing this tick. Values are stable so a host can sync them.</summary>
    public enum NpcAiState
    {
        Idle = 0,
        Patrol = 1,
        Hunt = 2,
        Flee = 3,
        Return = 4,
    }
}
