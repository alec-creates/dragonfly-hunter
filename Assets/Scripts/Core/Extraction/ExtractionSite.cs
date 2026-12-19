using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// One extraction zone in a marsh. A Burrow's <see cref="Position"/> is the mouth on the ground and its zone a short
    /// cylinder over it; a Canopy's is the centre of the perch, high over the reeds, and its zone a sphere around it.
    /// </summary>
    public readonly struct ExtractionSite
    {
        /// <summary>How far under and over a burrow's mouth a bug still counts as in it.</summary>
        public const float BurrowBelow = 2f;
        public const float BurrowAbove = 3.5f;

        public readonly ExtractionZoneKind Kind;
        public readonly Vector3 Position;
        public readonly float Radius;

        public ExtractionSite(ExtractionZoneKind kind, Vector3 position, float radius)
        {
            Kind = kind;
            Position = position;
            Radius = radius;
        }

        public bool Contains(Vector3 point)
        {
            if (Kind == ExtractionZoneKind.Canopy) return (point - Position).sqrMagnitude <= Radius * Radius;
            float dx = point.x - Position.x;
            float dz = point.z - Position.z;
            if (dx * dx + dz * dz > Radius * Radius) return false;
            return point.y >= Position.y - BurrowBelow && point.y <= Position.y + BurrowAbove;
        }
    }
}
