namespace DragonflyHunter.Core
{
    /// <summary>Where a snapping plant is in its cycle.</summary>
    public enum SnapPhase : byte
    {
        /// <summary>Open and waiting.</summary>
        Open = 0,
        /// <summary>Set off: opening wide and twitching before it snaps.</summary>
        Telegraph = 1,
        /// <summary>Snapped shut, slowly opening again.</summary>
        Shut = 2,
    }
}
