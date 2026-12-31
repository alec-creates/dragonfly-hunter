namespace DragonflyHunter.Core
{
    /// <summary>What the dragonfly's stamina means for the hunt right now.</summary>
    public enum StaminaMood
    {
        /// <summary>At least two strikes in hand: nothing to say.</summary>
        Fresh,
        /// <summary>One strike left.</summary>
        LastStrike,
        /// <summary>Too tired to strike.</summary>
        Spent,
        /// <summary>On a perch and filling up.</summary>
        Resting,
        /// <summary>On a perch and full: time to leave.</summary>
        Rested
    }
}
