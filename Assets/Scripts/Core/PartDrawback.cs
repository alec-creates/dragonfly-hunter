using System;

namespace DragonflyHunter.Core
{
    /// <summary>A trade-off that is a missing behaviour rather than a percentage. Gameplay asks <see cref="PartBuild.HasDrawback"/>.</summary>
    [Flags]
    public enum PartDrawback
    {
        None = 0,
        /// <summary>No dark vision: dusk and night stay dim.</summary>
        NoDarkVision = 1 << 0,
        NoNectarFeeding = 1 << 1,
        /// <summary>No bite at all.</summary>
        NoBite = 1 << 2,
        /// <summary>Slow to recover after a missed strike.</summary>
        SlowMissRecovery = 1 << 3,
        /// <summary>A grab breaks if you take a hit.</summary>
        GrabBreaksOnHit = 1 << 4,
        PoorHover = 1 << 5,
        /// <summary>The gain only applies in its situation (for example "no benefit while moving").</summary>
        SituationalOnly = 1 << 6,
    }
}
