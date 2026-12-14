namespace DragonflyHunter.Core
{
    /// <summary>
    /// What the body should do with <see cref="NpcDecision.Direction"/> this tick.
    /// The state can stay Ambush while the intent switches between holding still and striking.
    /// </summary>
    public enum NpcIntent
    {
        /// <summary>Do not translate. Ambush cover, or a dead bug.</summary>
        Hold = 0,
        Wander = 1,
        Forage = 2,
        /// <summary>Move along <see cref="NpcDecision.Direction"/>, which points away from the threat.</summary>
        Flee = 3,
        /// <summary>Move along <see cref="NpcDecision.Direction"/>, which points toward the prey.</summary>
        Approach = 4,
        /// <summary>
        /// Commit the existing catch. Dragonflies strike in the open; a mantis strike is a lunge,
        /// and the caller still resolves it with <see cref="PredationRules"/> or <see cref="MantisAmbushTracker.TryLunge"/>.
        /// </summary>
        Strike = 5,
    }
}
