using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Situations a part effect can depend on. Gameplay passes the flags that hold right now to
    /// <see cref="PartBuild.StatMultiplier(Stat, PartCondition)"/>; a situational modifier applies when all of its flags hold.
    /// </summary>
    [Flags]
    public enum PartCondition
    {
        None = 0,
        OverWater = 1 << 0,
        /// <summary>In open sunlight.</summary>
        Sunlight = 1 << 1,
        Daylight = 1 << 2,
        Dusk = 1 << 3,
        Perched = 1 << 4,
        /// <summary>Not moving at all.</summary>
        Still = 1 << 5,
        /// <summary>Moving slowly. Gameplay also sets this while perched or still.</summary>
        Slow = 1 << 6,
        InReeds = 1 << 7,
        Darting = 1 << 8,
        FlyingFast = 1 << 9,
        /// <summary>The first bite after a dart.</summary>
        AfterDart = 1 << 10,
        /// <summary>Targeting common (non-rare) prey.</summary>
        CommonPrey = 1 << 11,
    }
}
