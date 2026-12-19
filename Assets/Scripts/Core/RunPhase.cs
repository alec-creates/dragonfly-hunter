namespace DragonflyHunter.Core
{
    /// <summary>Where a marsh run is on its one-way clock (<see cref="MarshRunClock"/>). Night never turns back into Dawn.</summary>
    public enum RunPhase : byte
    {
        Dawn,
        Midday,
        Dusk,
        Night,
    }
}
