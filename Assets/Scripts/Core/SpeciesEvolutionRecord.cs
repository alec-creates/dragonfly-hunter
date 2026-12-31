using System;

namespace DragonflyHunter.Core
{
    /// <summary>Parts XP one species earned in an older version. Kept only so those saves load whole.</summary>
    [Serializable]
    public class SpeciesEvolutionRecord
    {
        /// <summary>A <see cref="SpeciesId"/> value, stored as an int like <see cref="LineageData.Species"/>.</summary>
        public int Species;
        public int Xp;
    }
}
