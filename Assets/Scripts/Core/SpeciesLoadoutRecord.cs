using System;
using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The parts a lineage last equipped on one species, from before every bug had its species' defaults. Kept only so those
    /// saves load whole.
    /// </summary>
    [Serializable]
    public class SpeciesLoadoutRecord
    {
        /// <summary>A <see cref="SpeciesId"/> value.</summary>
        public int Species;
        public List<string> PartIds = new List<string>();
    }
}
