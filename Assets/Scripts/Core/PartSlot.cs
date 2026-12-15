namespace DragonflyHunter.Core
{
    /// <summary>
    /// Where a part mounts on a bug, in the order of the design doc (docs/design/parts-evolution.md). Every species has
    /// one default part in every slot, so a build is always complete. Values index <see cref="PartBuild"/> slots and the
    /// saved loadout lists: append new slots, never renumber.
    /// </summary>
    public enum PartSlot
    {
        Wings = 0,
        Mouth = 1,
        Forelegs = 2,
        Eyes = 3,
        Abdomen = 4,
        Coloration = 5,
    }
}
