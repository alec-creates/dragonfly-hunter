using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// How easy prey picks its way: long straight legs to a point on the far side of its area, so a predicted meeting point
    /// is nearly always right. Maths only; the caller supplies the rolls.
    /// </summary>
    public static class StraightFlight
    {
        public const float MinLegSeconds = 2f;
        public const float MaxLegSeconds = 4f;
        // The far point is at least this share of the half size past the middle, so a leg always crosses it.
        private const float MinCross = 0.2f;

        /// <summary>The next point to fly to, across the area's middle from <paramref name="from"/>. Rolls are 0 to 1.</summary>
        public static Vector3 NextPoint(Vector3 from, Vector3 centre, Vector3 halfSize, float rollX, float rollY, float rollZ)
        {
            float sideX = from.x > centre.x ? -1f : 1f;
            float sideZ = from.z > centre.z ? -1f : 1f;
            return centre + new Vector3(
                sideX * Mathf.Lerp(MinCross, 1f, rollX) * halfSize.x,
                Mathf.Lerp(-1f, 1f, rollY) * halfSize.y,
                sideZ * Mathf.Lerp(MinCross, 1f, rollZ) * halfSize.z);
        }

        /// <summary>Seconds to hold a leg of <paramref name="distance"/> metres: it ends on arrival, never past the area.</summary>
        public static float LegSeconds(float distance, float speed, float roll)
        {
            float held = Mathf.Lerp(MinLegSeconds, MaxLegSeconds, roll);
            return speed > 0f ? Mathf.Min(held, distance / speed) : held;
        }
    }
}
