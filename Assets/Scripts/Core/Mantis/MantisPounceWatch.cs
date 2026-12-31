namespace DragonflyHunter.Core
{
    /// <summary>
    /// Spots a pounce from the replicated pounce readiness, for machines that do not move the mantis. Readiness only ever
    /// falls when a pounce spends it, so any drop is one, even if its take-off fell between two network updates. The first
    /// value seen is only a baseline: joining while the cooldown runs is not a pounce.
    /// </summary>
    public struct MantisPounceWatch
    {
        private float last;
        private bool started;

        /// <summary>True on the call where <paramref name="readiness"/> (0 just pounced, 1 ready) dropped.</summary>
        public bool Observe(float readiness)
        {
            bool pounced = started && readiness < last;
            last = readiness;
            started = true;
            return pounced;
        }
    }
}
