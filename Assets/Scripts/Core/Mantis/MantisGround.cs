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
        /// <summary>A rest height this close to the floor, in metres, is flat ground: nothing to look closer at.</summary>
        private const float FlatSlack = 0.001f;

        /// <summary>The floor's height: the ground hit when there is one, otherwise <paramref name="fallback"/>.</summary>
        public static float Floor(bool hasGround, float groundY, float fallback) => hasGround ? groundY : fallback;

        /// <summary>
        /// True when the feet are at <paramref name="floor"/> or within <paramref name="probe"/> metres above it. For a whole
        /// body that is its <see cref="RestHeight"/>, or it would count as falling on every steep bank.
        /// </summary>
        public static bool Grounded(float feetY, float floor, float probe) => feetY <= floor + Mathf.Max(0f, probe);

        /// <summary>
        /// The floor under <paramref name="feet"/>: the highest solid surface below them on <paramref name="layers"/>
        /// (triggers and <paramref name="self"/>'s own colliders left out), or <paramref name="fallback"/> where there is
        /// none. <paramref name="buffer"/> is reused between calls so a physics step allocates nothing.
        /// </summary>
        public static float FloorUnder(Vector3 feet, Transform self, int layers, float fallback, RaycastHit[] buffer)
        {
            bool found = TryHit(feet, self, layers, buffer, out RaycastHit ground);
            return Floor(found, found ? ground.point.y : 0f, fallback);
        }

        /// <summary>
        /// The height the feet have when the body rests on the ground here, facing <paramref name="yaw"/>: the
        /// <paramref name="floor"/> under the feet, or higher where a slope, a log or a ledge carries an end or the abdomen.
        /// </summary>
        public static float RestHeight(Vector3 feet, float yaw, in MantisFootprint footprint, float floor, Transform self, int layers,
            RaycastHit[] buffer)
        {
            Vector3 forward = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
            float rest = floor;
            if (TryHit(feet + forward * footprint.Front, self, layers, buffer, out RaycastHit front))
                rest = Mathf.Max(rest, front.point.y + footprint.Clearance(front.normal.y));
            if (TryHit(feet + forward * footprint.Back, self, layers, buffer, out RaycastHit back))
                rest = Mathf.Max(rest, back.point.y + footprint.Clearance(back.normal.y));
            // The abdomen is long enough to lie across something thin that the feet and the back end both miss.
            if (TryHit(feet + forward * (footprint.Back * 0.5f), self, layers, buffer, out RaycastHit middle))
                rest = Mathf.Max(rest, middle.point.y + footprint.MiddleClearance(middle.normal, new Vector3(forward.z, 0f, -forward.x)));
            // The clearances take the ground for a flat slope. A log curves away under the body, which then rests lower than
            // they say: the thinner the log, the further out, and a mantis standing "at rest" hung above it.
            if (rest - floor > FlatSlack && TryContact(feet, forward, footprint, floor, self, layers, buffer, out float contact))
                rest = Mathf.Min(rest, contact);
            return rest;
        }

        /// <summary>
        /// The height the feet have when the body, let down from just above, first touches something. False when that cannot
        /// be told: it already overlaps something up there, or there is more under it than the buffer holds.
        /// </summary>
        private static bool TryContact(Vector3 feet, Vector3 forward, in MantisFootprint footprint, float floor, Transform self,
            int layers, RaycastHit[] buffer, out float contact)
        {
            contact = floor;
            float start = feet.y + ProbeLift;
            float nearest = start - floor;
            if (nearest <= 0f) return false;
            Vector3 axis = feet + Vector3.up * (ProbeLift + footprint.AxisHeight);
            int count = Physics.CapsuleCastNonAlloc(axis + forward * footprint.Front, axis + forward * footprint.Back, footprint.Radius,
                Vector3.down, buffer, nearest, layers, QueryTriggerInteraction.Ignore);
            if (count >= buffer.Length) return false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = buffer[i];
                if (hit.collider == null || (self != null && hit.transform.IsChildOf(self))) continue;
                if (hit.distance <= 0f) return false;
                if (hit.distance < nearest) nearest = hit.distance;
            }
            contact = start - nearest;
            return true;
        }

        private static bool TryHit(Vector3 feet, Transform self, int layers, RaycastHit[] buffer, out RaycastHit best)
        {
            int count = Physics.RaycastNonAlloc(feet + Vector3.up * ProbeLift, Vector3.down, buffer, ProbeLift + SearchDepth,
                layers, QueryTriggerInteraction.Ignore);
            bool found = false;
            best = default;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = buffer[i];
                if (hit.collider == null || (self != null && hit.transform.IsChildOf(self))) continue;
                if (!found || hit.point.y > best.point.y)
                {
                    best = hit;
                    found = true;
                }
            }
            return found;
        }
    }
}
