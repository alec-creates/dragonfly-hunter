namespace DragonflyHunter.Core
{
    /// <summary>When a hazard plant acts on a bug.</summary>
    public enum HazardTrigger
    {
        /// <summary>Whenever an affected bug is inside it (damage at most once per hit cooldown per bug).</summary>
        Contact = 0,
        /// <summary>A bug it reacts to sets it off; after the telegraph it snaps on whatever is inside, then rearms.</summary>
        Snap = 1,
    }
}
