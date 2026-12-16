using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>A round clump of reeds. <see cref="Center"/> is world X/Z.</summary>
    public readonly struct MarshReedBed
    {
        public readonly Vector2 Center;
        public readonly float Radius;

        public MarshReedBed(Vector2 center, float radius)
        {
            Center = center;
            Radius = radius;
        }
    }
}
