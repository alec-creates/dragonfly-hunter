using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The short summary of the life that just ended, saved so quitting before pressing Continue does not lose it.
    /// <see cref="Pending"/> is true from the moment a life ends until the player continues; the next Play shows the
    /// card again. Plain fields so <c>JsonUtility</c> writes them, and an old save simply has none.
    /// </summary>
    [Serializable]
    public class LifeRecap
    {
        public bool Pending;
        /// <summary>True when the lineage died; false when eggs were laid and the next generation is waiting.</summary>
        public bool LineageEnded;
        public int Generation;
        public int EcoPoints;
        public int SecondsAlive;
        public int Hunts;
        public string Cause = "";
        /// <summary>One line of parts evolution, such as "Moth Lv 2: Night Vision Eyes unlocked". Empty on old saves.</summary>
        public string Progress = "";
    }
}
