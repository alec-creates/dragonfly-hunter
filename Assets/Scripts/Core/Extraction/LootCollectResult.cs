namespace DragonflyHunter.Core
{
    /// <summary>What happened to a sample offered to an abdomen.</summary>
    public enum LootCollectResult
    {
        /// <summary>It went into a free slot.</summary>
        Carried,
        /// <summary>The abdomen was full: the sample should drop into the world as a Gene Pod.</summary>
        Overflow,
        /// <summary>Not a real sample; nothing happens.</summary>
        Invalid,
    }
}
