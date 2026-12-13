namespace DragonflyHunter.Core
{
    /// <summary>
    /// One rare-prey catch. <see cref="IsFirstDiscovery"/> is true only the first time that gene is saved.
    /// </summary>
    public readonly struct GeneDiscovery
    {
        public readonly string MutationId;
        public readonly string GeneName;
        public readonly string SpeciesName;
        public readonly int BonusEp;
        public readonly bool IsFirstDiscovery;

        public GeneDiscovery(string mutationId, string geneName, string speciesName, int bonusEp, bool isFirstDiscovery)
        {
            MutationId = mutationId;
            GeneName = geneName;
            SpeciesName = speciesName;
            BonusEp = bonusEp;
            IsFirstDiscovery = isFirstDiscovery;
        }
    }
}
