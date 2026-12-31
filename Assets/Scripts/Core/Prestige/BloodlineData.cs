using System;
using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The bloodline file's contents. Plain fields so <c>JsonUtility</c> writes them. Read and changed only through
    /// <see cref="BloodlineProgress"/>, which cleans up whatever a file held.
    /// </summary>
    [Serializable]
    public class BloodlineData
    {
        /// <summary>Bump when the layout changes or a morph or instinct is added, so older builds leave the file alone.</summary>
        public const int CurrentVersion = 1;

        public int Version = CurrentVersion;
        /// <summary>Lives completed as an Apex Elder.</summary>
        public int BloodlineCount;
        /// <summary><see cref="MorphDefinition.Id"/>s. The default look is never listed.</summary>
        public List<string> UnlockedMorphs = new List<string>();
        /// <summary>The morph the latest completed life unlocked, or empty when there was none left for its species.</summary>
        public string LastUnlocked = "";
        /// <summary>The morph worn by each species that wears one: at most one id per species.</summary>
        public List<string> WornMorphs = new List<string>();
        /// <summary>An <see cref="InstinctId"/> by name.</summary>
        public string Instinct = "";
    }
}
