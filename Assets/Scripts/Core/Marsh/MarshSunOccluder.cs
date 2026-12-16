using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Something sunlight can stream through or past: a reed clump, a rock, a stretch of log. A round footprint at
    /// <see cref="Center"/> (world X/Z) of <see cref="Radius"/>, reaching up to world height <see cref="Top"/>.
    /// </summary>
    public readonly struct MarshSunOccluder
    {
        public readonly Vector2 Center;
        public readonly float Radius;
        public readonly float Top;

        public MarshSunOccluder(Vector2 center, float radius, float top)
        {
            Center = center;
            Radius = radius;
            Top = top;
        }
    }
}
