using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// The host's index of bugs in the shared marsh: player dragonflies now, NPC bugs from Phase 3.
    /// Bugs add themselves when they spawn on the host and remove themselves when they despawn, so the
    /// list never outlives a session. Static like <see cref="NetSession"/>, which it sits beside: shared
    /// prey and predators query it every frame and must not need a scene reference.
    /// </summary>
    public static class MarshBugs
    {
        private static readonly List<IMarshBug> bugs = new List<IMarshBug>();

        // Domain reload is off in this project: start each play session with an empty list.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => bugs.Clear();

        public static IReadOnlyList<IMarshBug> All => bugs;

        public static void Register(IMarshBug bug)
        {
            if (bug != null && !bugs.Contains(bug)) bugs.Add(bug);
        }

        public static void Unregister(IMarshBug bug) => bugs.Remove(bug);

        /// <summary>The huntable bug closest to a point within range, or null. Pass playersOnly while predators can only hunt players.</summary>
        public static IMarshBug FindNearestHuntable(Vector3 from, float maxDistance, bool playersOnly = false)
        {
            IMarshBug best = null;
            float bestSqr = maxDistance * maxDistance;
            for (int i = 0; i < bugs.Count; i++)
            {
                IMarshBug bug = bugs[i];
                if (!bug.IsHuntable || (playersOnly && !bug.IsPlayerControlled)) continue;
                float sqr = (bug.Body.position - from).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = bug;
                }
            }
            return best;
        }
    }
}
