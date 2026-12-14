using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// One life, as plain fields <c>JsonUtility</c> can write later. No dictionaries and no properties:
    /// a missing property would silently drop off the death screen and the save.
    /// <see cref="HasKiller"/> gates <see cref="KillerSpecies"/>. A starved life leaves the species at the default
    /// value, which is Dragonfly, so the screen must not read it unless <see cref="HasKiller"/> is set.
    /// Kill and assist Eco-Points on this record were already awarded when the bite landed.
    /// </summary>
    [Serializable]
    public sealed class LifeRecord
    {
        public int BugId;
        public int LineageId;
        public SpeciesId Species;
        public bool WasPlayer;
        public float SecondsAlive;
        public bool HasStage;
        public LifeStageId HighestStage;
        public int HighestInstar;
        public int NpcPreyEaten;
        public int PlayerPreyEaten;
        public int PvpKills;
        public float DamageDealt;
        public float DamageTaken;
        public int EggsLaid;
        public int NpcKillEcoPoints;
        public int PlayerKillEcoPoints;
        public int PvpKillEcoPoints;
        public int AssistEcoPoints;
        public bool IsComplete;
        public DeathCause Cause;
        public bool HasKiller;
        public SpeciesId KillerSpecies;
        public bool KillerWasPlayer;
        public int KillerLineageId;
    }
}
