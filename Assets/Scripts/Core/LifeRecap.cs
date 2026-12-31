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
        /// <summary>From saves made while finished lives unlocked parts. Nothing writes or shows it now; it stays so those files load whole.</summary>
        public string Progress = "";
        /// <summary>
        /// This and the next three are from saves made while a run could end by extracting. Nothing writes or shows them
        /// now; they stay so those files load whole.
        /// </summary>
        public bool Extracted;
        public string ExtractedVia = "";
        public int SamplesBanked;
        public string NewGenes = "";
        /// <summary>The species' name. Empty on old saves, like the rest of the permadeath card's lines below.</summary>
        public string Species = "";
        /// <summary>The highest <see cref="GrowthStage"/> reached, by name.</summary>
        public string PeakStage = "";
        /// <summary>Flies caught by an intercept dash.</summary>
        public int InterceptKills;
        /// <summary>Most catches and kills in a row (<see cref="LifeRecapTracker"/>).</summary>
        public int LongestStreak;
        /// <summary>True when this life held the marsh's apex territory to its defense goal.</summary>
        public bool TerritoryHeld;
        /// <summary>True when this life added to the bloodline. What it unlocked is <see cref="BloodlineProgress.LastUnlocked"/>.</summary>
        public bool BloodlineEarned;
    }
}
