using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The glass round a generated marsh (<see cref="MarshLayout.Bounds"/>): how strongly it shows near a bug and how a
    /// bug that reaches it is nudged back. Positions are world X/Z on the ground plane, as in the layout. The glass never
    /// hurts: a bug in the contact strip loses its outward speed and drifts back in.
    /// </summary>
    public static class TerrariumGlassRules
    {
        /// <summary>The bump starts this many metres from the glass and is full strength at the glass.</summary>
        public const float ContactZone = 1f;

        /// <summary>Metres from <paramref name="point"/> to the nearest wall; negative outside the glass.</summary>
        public static float DistanceToGlass(Rect bounds, Vector2 point)
        {
            float toX = Mathf.Min(point.x - bounds.xMin, bounds.xMax - point.x);
            float toZ = Mathf.Min(point.y - bounds.yMin, bounds.yMax - point.y);
            return Mathf.Min(toX, toZ);
        }

        /// <summary>The unit direction from the nearest wall back into the marsh.</summary>
        public static Vector2 InwardNormal(Rect bounds, Vector2 point)
        {
            float left = point.x - bounds.xMin;
            float right = bounds.xMax - point.x;
            float back = point.y - bounds.yMin;
            float front = bounds.yMax - point.y;
            float least = Mathf.Min(Mathf.Min(left, right), Mathf.Min(back, front));
            if (least == left) return Vector2.right;
            if (least == right) return Vector2.left;
            if (least == back) return Vector2.up;
            return Vector2.down;
        }

        /// <summary>0 when the glass is <paramref name="fadeInDistance"/> or more away, rising smoothly to 1 at the glass.</summary>
        public static float Visibility(float distance, float fadeInDistance)
        {
            if (fadeInDistance <= 0f) return distance <= 0f ? 1f : 0f;
            float t = Mathf.Clamp01(1f - distance / fadeInDistance);
            return t * t * (3f - 2f * t);
        }

        /// <summary>
        /// The velocity after a soft bump: inside the contact strip, any speed toward the glass is replaced by an inward
        /// drift of up to <paramref name="strength"/> m/s, growing as the bug gets closer. Elsewhere it is unchanged.
        /// </summary>
        public static Vector3 Bump(Rect bounds, Vector3 position, Vector3 velocity, float strength)
        {
            var flat = new Vector2(position.x, position.z);
            float distance = DistanceToGlass(bounds, flat);
            if (distance >= ContactZone || strength <= 0f) return velocity;
            Vector2 inward = InwardNormal(bounds, flat);
            float depth = Mathf.Clamp01(1f - distance / ContactZone);
            float wanted = strength * depth;
            float along = velocity.x * inward.x + velocity.z * inward.y;
            if (along >= wanted) return velocity;
            float add = wanted - along;
            return new Vector3(velocity.x + inward.x * add, velocity.y, velocity.z + inward.y * add);
        }
    }
}
