using System.Collections.Generic;

namespace DragonflyHunter.Networking
{
    /// <summary>The bugs one Razor Wings dash has already cut, so each takes one cut per pass. Plain C#.</summary>
    public sealed class DashCuts
    {
        private readonly List<ulong> cut = new List<ulong>(4);
        private bool wasDarting;

        /// <summary>Call every frame. True while darting; a new dart forgets the last one's targets.</summary>
        public bool Track(bool darting)
        {
            if (darting && !wasDarting) cut.Clear();
            wasDarting = darting;
            return darting;
        }

        /// <summary>A new dash started (two dashes can run back to back): forget the last one's targets.</summary>
        public void NewPass() => cut.Clear();

        /// <summary>True the first time <paramref name="id"/> is passed during this dart.</summary>
        public bool TryAdd(ulong id)
        {
            if (cut.Contains(id)) return false;
            cut.Add(id);
            return true;
        }
    }
}
