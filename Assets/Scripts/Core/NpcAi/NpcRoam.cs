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

        // A walker looks this far ahead for water, plus what its steering lag carries it.
        private const float ShoreMargin = 0.25f;
        private const float ShoreLagSeconds = 0.25f;
        // How far a walker turns aside to follow a shoreline, in 30 degree steps. Under 90, so it always gets nearer to where
        // it is going and comes to rest at the nearest shore instead of pacing along it.
        private const int ShoreTurns = 2;

        /// <summary>
        /// A walker's <paramref name="velocity"/>, turned along the shore where it would lead into a pond, or zero when the
        /// water is squarely in the way. One that is already in the water walks on, so it can get out.
        /// </summary>
        public static Vector2 OnLand(MarshLayout layout, Vector2 position, Vector2 velocity)
        {
            float speed = velocity.magnitude;
            if (speed < 1e-4f || MarshLayoutQueries.InWater(layout, position)) return velocity;
            Vector2 ahead = velocity / speed * (ShoreMargin + speed * ShoreLagSeconds);
            if (IsDry(layout, position, ahead)) return velocity;
            for (int turn = 1; turn <= ShoreTurns; turn++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float angle = side * turn * 30f * Mathf.Deg2Rad;
                    if (IsDry(layout, position, Turned(ahead, angle))) return Turned(velocity, angle);
                }
            }
            return Vector2.zero;
        }

        // Looks just in front as well as at the far end, which can lie past a corner of the pond.
        private static bool IsDry(MarshLayout layout, Vector2 position, Vector2 ahead) =>
            !MarshLayoutQueries.InWater(layout, position + ahead) && !MarshLayoutQueries.InWater(layout, position + ahead * 0.2f);

        private static Vector2 Turned(Vector2 v, float radians)
        {
            float cos = Mathf.Cos(radians);
            float sin = Mathf.Sin(radians);
            return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
        }

        private static float Allowed(float metresLeft) => Mathf.Max(0f, metresLeft) * EasePerMetre;
    }
}
