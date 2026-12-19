namespace DragonflyHunter.Core
{
    /// <summary>
    /// One rare gene carried in a bug's abdomen, from eating rare prey or picking up a dropped Gene Pod. It is only
    /// worth anything once banked at an extraction zone (<see cref="GeneVault"/>); dying drops it for others to steal.
    /// </summary>
    public readonly struct GeneSample
    {
        public readonly string MutationId;
        public readonly string GeneName;
        public readonly string SpeciesName;
        /// <summary>EP paid out when the sample is banked.</summary>
        public readonly int BonusEp;

        public GeneSample(string mutationId, string geneName, string speciesName, int bonusEp)
        {
            MutationId = mutationId ?? "";
            GeneName = geneName ?? "";
            SpeciesName = speciesName ?? "";
            BonusEp = bonusEp > 0 ? bonusEp : 0;
        }

        /// <summary>False for a default sample or one naming no gene.</summary>
        public bool IsValid => !string.IsNullOrEmpty(MutationId);

        /// <summary>
        /// A sample of an unlockable catalog gene, with its name filled in from the catalog and the species falling back to
        /// the gene's source species. Returns false for unknown ids and ordinary mutations.
        /// </summary>
        public static bool TryCreate(string mutationId, string speciesName, int bonusEp, out GeneSample sample)
        {
            sample = default;
            string id = string.IsNullOrEmpty(mutationId) ? "" : mutationId.Trim();
            MutationDefinition mutation = EvolutionCatalog.GetMutation(id);
            if (mutation == null || !mutation.RequiresUnlock) return false;
            string species = string.IsNullOrEmpty(speciesName) ? "" : speciesName.Trim();
            if (species.Length == 0) species = string.IsNullOrEmpty(mutation.SourceSpecies) ? mutation.Name : mutation.SourceSpecies;
            sample = new GeneSample(mutation.Id, mutation.Name, species, bonusEp);
            return true;
        }
    }
}
