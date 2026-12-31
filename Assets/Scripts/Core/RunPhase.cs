namespace DragonflyHunter.Core
{
    /// <summary>Where an extraction run is on its one-way clock (<see cref="MarshRunClock"/>). Night never turns back into Dawn; the marsh's normal day loops and has no phases.</summary>
    public enum RunPhase : byte
    {
        Dawn,
        Midday,
        Dusk,
        Night,
    }
}
