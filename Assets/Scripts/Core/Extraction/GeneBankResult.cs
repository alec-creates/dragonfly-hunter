using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>What banking a set of samples did: how many went in, which genes were new, and the EP they pay.</summary>
    public sealed class GeneBankResult
    {
        public int Banked { get; internal set; }
        public int Duplicates { get; internal set; }
        public int BonusEp { get; internal set; }
        /// <summary>Gene names unlocked for the first time, in banking order.</summary>
        public List<string> NewGeneNames { get; } = new List<string>();
        /// <summary>Every banked sample, in order, so the game can announce each one.</summary>
        public List<GeneDiscovery> Discoveries { get; } = new List<GeneDiscovery>();
    }
}
