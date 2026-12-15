namespace DragonflyHunter.Core
{
    /// <summary>
    /// Where an evolved part mounts on a bug. Every species has one default part in every slot, so a build is always
    /// complete. Values index <see cref="PartBuild"/> arrays: append new slots, never renumber.
    /// </summary>
    public enum PartSlot
    {
        Eyes = 0,
        Antennae = 1,
        Mouthparts = 2,
        Legs = 3,
        Wings = 4,
    }
}
