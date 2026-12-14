namespace DragonflyHunter.Core
{
    /// <summary>How many logged kills had this victim species. One row of <see cref="PlaytestStats"/>.</summary>
    public readonly struct SpeciesKillCount
    {
        public readonly SpeciesId Species;
        public readonly int Kills;

        public SpeciesKillCount(SpeciesId species, int kills)
        {
            Species = species;
            Kills = kills;
        }
    }
}
