using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The dry space under a fern or leaf: an upright cylinder from <see cref="Bottom"/> to <see cref="Top"/> within
    /// <see cref="Radius"/> of a centre on the ground plane. Pure geometry, so host and clients agree without a message.
    /// </summary>
    public readonly struct ShelterZone
    {
        public readonly Vector2 Centre;
        public readonly float Radius;
        public readonly float Bottom;
        public readonly float Top;

        public ShelterZone(Vector3 canopy, float radius, float depth)
        {
            Centre = new Vector2(canopy.x, canopy.z);
            Radius = radius > 0f ? radius : 0f;
            Top = canopy.y;
            Bottom = canopy.y - (depth > 0f ? depth : 0f);
        }

        public bool Covers(Vector3 point)
        {
            if (point.y > Top || point.y < Bottom) return false;
            float dx = point.x - Centre.x;
            float dz = point.z - Centre.y;
            return dx * dx + dz * dz <= Radius * Radius;
        }
    }
}
