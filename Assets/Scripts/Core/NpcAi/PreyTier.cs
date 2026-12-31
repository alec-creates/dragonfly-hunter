namespace DragonflyHunter.Core
{
    /// <summary>How hard a bug is to catch with a predicted, committed dash. <see cref="PreyTiers"/> says which is which.</summary>
    public enum PreyTier
    {
        /// <summary>Not prey for a dragonfly.</summary>
        None = 0,
        /// <summary>Flies long straight legs and never dodges: a fair prediction catches it.</summary>
        Easy = 1,
        /// <summary>Jukes on a steady beat (<see cref="JukeRhythm"/>): release just after a juke and the lead point holds.</summary>
        Erratic = 2,
        /// <summary>Sidesteps a dash once, then needs a moment (<see cref="DodgeReflex"/>): bait the dodge or dash from close.</summary>
        Evasive = 3,
    }
}
