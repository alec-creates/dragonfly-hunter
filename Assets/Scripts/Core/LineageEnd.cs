namespace DragonflyHunter.Core
{
    /// <summary>
    /// What a lineage ending (a death, or Abandon Run from the pause menu) does to the save, as plain rules: genetic
    /// memory is banked and a fresh generation-1 lineage takes over, starting with the memory bonus and keeping the
    /// per-species part loadouts. It needs a species again, so Species Select opens for it. Banked genes, the
    /// account, the best generation and saved Creature Editor blueprints (files on disk) are never touched.
    /// </summary>
    public static class LineageEnd
    {
        /// <summary>Genetic memory a lineage earns as it ends: per generation it finished, plus a tenth of its unspent EP.</summary>
        public static int MemoryFor(LineageData lineage, int memoryPerGeneration) =>
            lineage == null ? 0 : (lineage.Generation - 1) * memoryPerGeneration + lineage.EvolutionPoints / 10;

        /// <summary>
        /// Ends <paramref name="save"/>'s lineage and returns it. <paramref name="memoryEarned"/> is what was banked; the new
        /// lineage starts with the banked memory as bonus EP, capped at <paramref name="maxStartingBonus"/>.
        /// </summary>
        public static LineageData Apply(SaveData save, int memoryPerGeneration, int maxStartingBonus, out int memoryEarned)
        {
            LineageData fallen = save.Lineage ?? new LineageData();
            memoryEarned = MemoryFor(fallen, memoryPerGeneration);
            save.GeneticMemory += memoryEarned;
            int bonus = save.GeneticMemory < maxStartingBonus ? save.GeneticMemory : maxStartingBonus;
            // Builds are remembered per species across lineages, so the next one starts from the last build.
            save.Lineage = new LineageData { EvolutionPoints = bonus, PartLoadouts = fallen.PartLoadouts };
            return fallen;
        }
    }
}
