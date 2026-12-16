using System;

namespace DragonflyHunter.Core
{
    /// <summary>Which bugs a hazard plant's effect reaches. Flies are prey from a spawner, not a species.</summary>
    [Flags]
    public enum HazardTargets
    {
        None = 0,
        Fly = 1,
        Moth = 2,
        Dragonfly = 4,
        Mantis = 8,
        /// <summary>Every species bug (players and NPCs), not flies.</summary>
        Bugs = Moth | Dragonfly | Mantis,
        All = Bugs | Fly,
    }
}
