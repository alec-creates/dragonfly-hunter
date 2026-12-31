namespace DragonflyHunter.Core
{
    /// <summary>
    /// A species' own account of a life coming to an end, for <see cref="GameSession.CompleteGeneration"/>.
    /// <see cref="Ascended"/> means the life goal landed: pond eggs, a bloom clutch, or an ootheca.
    /// </summary>
    public readonly struct LifeCompletion
    {
        public readonly SpeciesId Species;
        public readonly bool Ascended;
        public readonly int EggsLaid;
        public readonly int SurvivalMilestones;

        public LifeCompletion(SpeciesId species, bool ascended, int eggsLaid, int survivalMilestones)
        {
            Species = species;
            Ascended = ascended;
            EggsLaid = eggsLaid;
            SurvivalMilestones = survivalMilestones;
        }
    }
}
