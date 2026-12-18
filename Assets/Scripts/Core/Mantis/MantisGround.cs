using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Where the walking mantis's floor is. The floor is the nearest solid surface under its feet (the marsh's ground mesh,
    /// a log, a rock); only where nothing solid is under it (the Arena's flat clearing, which has no ground collider) does
    /// the fixed fallback height count. A fixed floor alone held the mantis at y 0 over marsh ground that sits lower, so it
    /// floated. The mantis's own colliders are never its floor.
    /// </summary>
    public static class MantisGround
    {
        /// <summary>The floor ray starts this far above the feet, inside the body, so a slight sink still finds the ground.</summary>
        public const float ProbeLift = 0.2f;
        /// <summary>How far below the feet the floor is looked for, in metres.</summary>
        public const float SearchDepth = 30f;

        /// <summary>The floor's height: the ground hit when there is one, otherwise <paramref name="fallback"/>.</summary>
        public static float Floor(bool hasGround, float groundY, float fallback) => hasGround ? groundY : fallback;

        /// <summary>True when the feet are on the floor or within <paramref name="probe"/> metres above it.</summary>
        public static bool Grounded(float feetY, float floor, float probe) => feetY <= floor + Mathf.Max(0f, probe);

        /// <summary>
        /// The floor under <paramref name="feet"/>: the highest solid surface below them on <paramref name="layers"/>
        /// (triggers and <paramref name="self"/>'s own colliders left out), or <paramref name="fallback"/> where there is
        /// none. <paramref name="buffer"/> is reused between calls so a physics step allocates nothing.
        /// </summary>
        public static float FloorUnder(Vector3 feet, Transform self, int layers, float fallback, RaycastHit[] buffer)
        {
            int count = Physics.RaycastNonAlloc(feet + Vector3.up * ProbeLift, Vector3.down, buffer, ProbeLift + SearchDepth,
                layers, QueryTriggerInteraction.Ignore);
            bool found = false;
            float best = 0f;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = buffer[i];
                if (hit.collider == null || (self != null && hit.transform.IsChildOf(self))) continue;
                if (!found || hit.point.y > best)
                {
                    best = hit.point.y;
                    found = true;
                }
            }
            return Floor(found, best, fallback);
        }
    }
}
