namespace DragonflyHunter.Adult
{
    /// <summary>
    /// A chase target with bursts of speed beyond a dart (the walking mantis): the chase camera opens its field of view a
    /// little while it sprints and a little more through a pounce (<see cref="DragonflyHunter.Core.ChaseFovKick"/>).
    /// </summary>
    public interface IChaseBurst
    {
        /// <summary>True while sprinting on the ground.</summary>
        bool IsSprinting { get; }

        /// <summary>True from a pounce's take-off until shortly after.</summary>
        bool IsPouncing { get; }
    }
}
