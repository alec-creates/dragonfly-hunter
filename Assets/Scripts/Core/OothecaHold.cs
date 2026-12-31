namespace DragonflyHunter.Core
{
    /// <summary>
    /// The hold that lays a mantis's egg case. Unlike the dragonfly's, which only drains, any break ends it at once, and
    /// after a break the key has to come up first, so a mantis that was just hit never finishes its life by accident.
    /// </summary>
    public sealed class OothecaHold
    {
        /// <summary>The same two seconds as the dragonfly's clutch at the pond.</summary>
        public const float LaySeconds = 2f;

        private bool needsRelease;

        /// <summary>0 to 1 toward a laid egg case.</summary>
        public float Progress { get; private set; }

        /// <summary>
        /// One frame. <paramref name="allowed"/> is <see cref="EggLayingRules.CanLayOotheca"/> beside the reed, and
        /// <paramref name="disturbed"/> a hit or a grab. True once, on the frame the egg case is laid.
        /// </summary>
        public bool Tick(float deltaTime, bool allowed, bool held, bool disturbed)
        {
            if (!held) needsRelease = false;
            if (!allowed || !held || disturbed || needsRelease)
            {
                needsRelease |= held && Progress > 0f;
                Progress = 0f;
                return false;
            }
            if (deltaTime > 0f) Progress += deltaTime / LaySeconds;
            if (Progress < 1f) return false;
            Progress = 0f;
            needsRelease = true;
            return true;
        }
    }
}
