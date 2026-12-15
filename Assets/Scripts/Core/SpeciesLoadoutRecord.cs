using System;
using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The parts a lineage last equipped on one species. Ids are re-checked on load, so a removed or retuned part
    /// falls back to the species default instead of breaking the save.
    /// </summary>
    [Serializable]
    public class SpeciesLoadoutRecord
    {
        /// <summary>A <see cref="SpeciesId"/> value.</summary>
        public int Species;
        public List<string> PartIds = new List<string>();
    }
}
