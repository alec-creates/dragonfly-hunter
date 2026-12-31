using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Where the catch check starts from in a physics step. A strike moves further in one step than a fly is wide, so the
    /// check has to cover the path flown, not only where it ended.
    /// </summary>
    public static class CatchSweep
    {
        /// <summary>Steps longer than this many metres are a respawn or a teleport, not flight.</summary>
        public const float LongestStep = 4f;

        // Slower than this share of the basket per step nothing can slip through, and a sweep would only give the tail legs.
        private const float ShortestShare = 0.35f;

        /// <summary>
        /// The other end of the swept check that ends at <paramref name="basket"/>: the basket itself in slow flight, or
        /// where the body was a step ago in a strike.
        /// </summary>
        public static Vector3 From(Vector3 previousBody, Vector3 body, Vector3 basket, float basketRadius)
        {
            float moved = (body - previousBody).magnitude;
            return moved >= basketRadius * ShortestShare && moved <= LongestStep ? previousBody : basket;
        }
    }
}
