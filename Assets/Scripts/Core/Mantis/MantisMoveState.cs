namespace DragonflyHunter.Core
{
    /// <summary>What a mantis body is doing, as decided by <see cref="MantisLocomotion"/>.</summary>
    public enum MantisMoveState
    {
        Grounded,
        Walking,
        Hopping,
        /// <summary>Airborne without a hop, or after a glide ended. The mantis only falls.</summary>
        Falling,
        Gliding,
    }
}
