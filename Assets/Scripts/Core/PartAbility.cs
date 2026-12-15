using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Behaviour a part turns on that a percentage cannot express. Gameplay asks <see cref="PartBuild.HasAbility"/>.
    /// Values are flags on catalog rows only, never saved, so they may be reordered while nothing reads them as ints.
    /// </summary>
    [Flags]
    public enum PartAbility
    {
        None = 0,
        /// <summary>Clearer sight in dusk and night lighting.</summary>
        NightVision = 1,
        /// <summary>Marks rare prey (the ones that teach genes) on the HUD from range.</summary>
        RarePreyIndicator = 2,
        /// <summary>A dash or jet that connects with prey or a rival deals strike damage.</summary>
        DashDamage = 4,
        /// <summary>Holding still in cover makes predators slower to notice you.</summary>
        AmbushCamouflage = 8,
    }
}
