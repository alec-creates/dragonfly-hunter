namespace DragonflyHunter.Core
{
    /// <summary>
    /// What a lineage ending (a death, or Abandon Run from the pause menu) does to the save, as plain rules: a
    /// fresh generation-1 lineage takes over, keeping the saved part records. It needs a species again, so Species Select
    /// opens for it. Banked genes and the best generation are never touched.
    /// </summary>
    public static class LineageEnd
    {
        /// <summary>Ends <paramref name="save"/>'s lineage and returns it.</summary>
        public static LineageData Apply(SaveData save)
        {
            LineageData fallen = save.Lineage ?? new LineageData();
            save.Lineage = new LineageData { PartLoadouts = fallen.PartLoadouts };
            return fallen;
        }
    }
}
