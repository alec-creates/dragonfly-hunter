using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Banks extracted Gene Samples into the permanent save: each sample's gene joins <see cref="SaveData.UnlockedGenes"/>
    /// (once; a repeat still pays its EP). It writes nothing else, so the lineage, part loadouts and the Creature
    /// Editor's saved blueprints (separate files, see <see cref="CreatureBuildStore"/>) are never touched. Plain C#.
    /// </summary>
    public static class GeneVault
    {
        public static GeneBankResult Bank(SaveData save, IReadOnlyList<GeneSample> samples)
        {
            var result = new GeneBankResult();
            if (save == null || samples == null) return result;
            if (save.UnlockedGenes == null) save.UnlockedGenes = new List<string>();

            for (int i = 0; i < samples.Count; i++)
            {
                GeneSample sample = samples[i];
                MutationDefinition mutation = sample.IsValid ? EvolutionCatalog.GetMutation(sample.MutationId) : null;
                if (mutation == null || !mutation.RequiresUnlock) continue;

                bool first = !save.UnlockedGenes.Contains(mutation.Id);
                if (first)
                {
                    save.UnlockedGenes.Add(mutation.Id);
                    result.NewGeneNames.Add(mutation.Name);
                }
                else
                {
                    result.Duplicates++;
                }
                result.Banked++;
                result.BonusEp += sample.BonusEp;
                result.Discoveries.Add(new GeneDiscovery(mutation.Id, mutation.Name, sample.SpeciesName, sample.BonusEp, first));
            }
            return result;
        }
    }
}
