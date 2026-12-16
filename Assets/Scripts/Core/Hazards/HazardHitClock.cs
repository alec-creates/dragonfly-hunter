using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// One plant's memory of when it last hurt each bug, so brushing through a thornbush stings once a second instead of
    /// every frame. Keyed by the bug's combat id; old entries are forgotten as they expire.
    /// </summary>
    public sealed class HazardHitClock
    {
        private readonly Dictionary<int, float> readyAt = new Dictionary<int, float>();
        private readonly List<int> expired = new List<int>();

        /// <summary>True (and the bug's cooldown starts) if this plant may hurt bug <paramref name="bugId"/> now.</summary>
        public bool TryHit(int bugId, float now, float cooldown)
        {
            if (readyAt.TryGetValue(bugId, out float ready) && now < ready) return false;
            readyAt[bugId] = now + (cooldown > 0f ? cooldown : 0f);
            return true;
        }

        public bool IsCoolingDown(int bugId, float now) => readyAt.TryGetValue(bugId, out float ready) && now < ready;

        /// <summary>Drops bugs whose cooldown has run out. Call now and then, not every frame.</summary>
        public void Forget(float now)
        {
            expired.Clear();
            foreach (KeyValuePair<int, float> entry in readyAt)
                if (now >= entry.Value) expired.Add(entry.Key);
            for (int i = 0; i < expired.Count; i++) readyAt.Remove(expired[i]);
        }

        public int Count => readyAt.Count;
    }
}
