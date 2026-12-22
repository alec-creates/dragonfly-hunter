namespace DragonflyHunter.Core
{
    /// <summary>The bloodline's inherited habits; one is active at a time. Saved by name, so never rename one.</summary>
    public enum InstinctId
    {
        None,
        /// <summary>Birds find it harder to spot the dragonfly on a perch.</summary>
        SilentPerch,
        /// <summary>Flight stamina comes back faster on a perch.</summary>
        SunWarmUp,
        /// <summary>The compound focus picks targets from a wider cone.</summary>
        WiderFocus,
    }
}
