namespace DragonflyHunter.Adult
{
    /// <summary>An adult the local player flies that has a dash and maybe Dust Burst: the dragonfly or the moth.</summary>
    public interface IAbilityFlyer
    {
        FlightAbilities Abilities { get; }

        /// <summary>True while it is enabled and flown on this machine.</summary>
        bool IsFlownHere { get; }
    }
}
