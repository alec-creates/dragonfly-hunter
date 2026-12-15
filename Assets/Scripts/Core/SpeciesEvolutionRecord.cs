using System;

namespace DragonflyHunter.Core
{
    /// <summary>Saved parts-evolution XP for one species. Missing records mean 0 XP, level 1.</summary>
    [Serializable]
    public class SpeciesEvolutionRecord
    {
        /// <summary>A <see cref="SpeciesId"/> value, stored as an int like <see cref="LineageData.Species"/>.</summary>
        public int Species;
        public int Xp;
    }
}
