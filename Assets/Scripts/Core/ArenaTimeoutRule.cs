namespace DragonflyHunter.Core
{
    /// <summary>How an arena round that runs out of time is settled.</summary>
    public enum ArenaTimeoutRule
    {
        /// <summary>The standing bug with the highest health fraction wins; an exact tie is a drawn round.</summary>
        HighestHealth = 0,
        /// <summary>Running out of time is always a drawn round.</summary>
        Draw = 1,
    }
}
