using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// How an NPC is kept from going too far: the part of its wanted velocity that leads out past a limit eases to nothing
    /// as it nears the limit, and the rest is left alone. It slows, then slides along the edge; it is never pushed back, so
    /// it cannot flip between chasing and retreating there. Going home is the brain's decision. Ground plane (X/Z).
    /// </summary>
    public static class NpcRoam
    {
        // Outward speed allowed per metre left. Low enough that the body's own steering lag does not carry it far past.
        private const float EasePerMetre = 2f;

        /// <summary><paramref name="velocity"/> without what would carry the bug out of <paramref name="bounds"/>.</summary>
        public static Vector2 InBounds(Vector2 position, Vector2 velocity, Rect bounds)
        {
            velocity.x = Mathf.Clamp(velocity.x, -Allowed(position.x - bounds.xMin), Allowed(bounds.xMax - position.x));
            velocity.y = Mathf.Clamp(velocity.y, -Allowed(position.y - bounds.yMin), Allowed(bounds.yMax - position.y));
            return velocity;
        }

        /// <summary><paramref name="velocity"/> without what would carry the bug past <paramref name="leash"/> metres from home.</summary>
        public static Vector2 OnLeash(Vector2 position, Vector2 velocity, Vector2 home, float leash)
        {
            Vector2 offset = position - home;
            float distance = offset.magnitude;
            if (distance < 1e-3f) return velocity;
            Vector2 outward = offset / distance;
            float excess = Vector2.Dot(velocity, outward) - Allowed(leash - distance);
            return excess > 0f ? velocity - outward * excess : velocity;
        }

        private static float Allowed(float metresLeft) => Mathf.Max(0f, metresLeft) * EasePerMetre;
    }
}
