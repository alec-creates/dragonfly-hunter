namespace DragonflyHunter.Core
{
    /// <summary>What one <see cref="PartsEvolutionService.RecordFinishedLife"/> call added for a species.</summary>
    public readonly struct PartsEvolutionReward
    {
        public readonly SpeciesId Species;
        public readonly int XpGained;
        public readonly int XpTotal;
        public readonly int PreviousLevel;
        public readonly int Level;
        /// <summary>Parts added to the account by this call. Fill a list with the overload that takes one to see which.</summary>
        public readonly int PartsUnlocked;
        /// <summary>The part of <see cref="XpGained"/> that came from first-time milestones.</summary>
        public readonly int MilestoneXp;

        public PartsEvolutionReward(SpeciesId species, int xpGained, int xpTotal, int previousLevel, int level, int partsUnlocked,
            int milestoneXp = 0)
        {
            MilestoneXp = milestoneXp;
            Species = species;
            XpGained = xpGained;
            XpTotal = xpTotal;
            PreviousLevel = previousLevel;
            Level = level;
            PartsUnlocked = partsUnlocked;
        }

        public bool LeveledUp => Level > PreviousLevel;
    }
}
