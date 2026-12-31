using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Keeps the way ahead of a flying hunter from going empty. When nothing to eat is near the stretch it is about to
    /// cross, one far-off fly nobody is near moves to a point beyond where its arrival could be seen
    /// (<see cref="SpawnSight.ClearDistance"/>). The number of flies never changes. Maths only, on the ground plane (X/Z).
    /// </summary>
    public static class PreyRefill
    {
        /// <summary>How far ahead, in metres, the stretch that must hold prey is centred.</summary>
        public const float LookAhead = 24f;
        /// <summary>Prey this close to that centre counts.</summary>
        public const float QuietRadius = 20f;
        /// <summary>Only a fly at least this far from every player may be moved.</summary>
        public const float DonorDistance = 45f;
        /// <summary>The farthest ahead a moved fly appears. The nearest is <see cref="SpawnSight.ClearDistance"/>.</summary>
        public const float FarthestAhead = 38f;
        private const float SpreadDegrees = 27f;

        /// <summary>The middle of the stretch ahead, slid back inside <paramref name="limits"/> near the marsh's edge.</summary>
        public static Vector2 StretchAhead(Vector2 hunter, Vector2 heading, Rect limits)
        {
            Vector2 ahead = hunter + heading.normalized * LookAhead;
            return new Vector2(Mathf.Clamp(ahead.x, limits.xMin, limits.xMax), Mathf.Clamp(ahead.y, limits.yMin, limits.yMax));
        }

        public static bool Counts(Vector2 prey, Vector2 stretch) => (prey - stretch).sqrMagnitude < QuietRadius * QuietRadius;

        /// <summary>A spot ahead for a moved fly, from two rolls in 0 to 1. False when it falls outside
        /// <paramref name="limits"/> or where it would not count as filling the stretch.</summary>
        public static bool TryPoint(Vector2 hunter, Vector2 heading, Rect limits, float rollAngle, float rollDistance, out Vector2 point)
        {
            float angle = Mathf.Lerp(-SpreadDegrees, SpreadDegrees, rollAngle) * Mathf.Deg2Rad;
            float cos = Mathf.Cos(angle);
            float sin = Mathf.Sin(angle);
            Vector2 d = heading.normalized;
            var turned = new Vector2(d.x * cos - d.y * sin, d.x * sin + d.y * cos);
            point = hunter + turned * Mathf.Lerp(SpawnSight.ClearDistance, FarthestAhead, rollDistance);
            return d != Vector2.zero && limits.Contains(point) && Counts(point, StretchAhead(hunter, heading, limits));
        }
    }
}
