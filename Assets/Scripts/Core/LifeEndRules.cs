namespace DragonflyHunter.Core
{
    /// <summary>When a life can still be lost. Kept apart from <see cref="RunState"/> so it can be tested without a scene.</summary>
    public static class LifeEndRules
    {
        /// <summary>
        /// False once the life is over. Laying eggs finishes it for good: online, a bite already on its way when the eggs
        /// were laid must not turn the finished generation into a death, nor end the next one while the screen is still
        /// fading to it (<paramref name="transitioning"/>). The Arena ignores the marsh lineage's state.
        /// </summary>
        public static bool CanDie(bool isDead, bool inArena, bool generationComplete, bool transitioning) =>
            !isDead && (inArena || (!generationComplete && !transitioning));
    }
}
