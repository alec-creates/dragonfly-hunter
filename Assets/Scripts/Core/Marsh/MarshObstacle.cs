using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// A log or rock. <see cref="Size"/> is a log's length or a rock's diameter, in metres; <see cref="Radius"/> is the
    /// footprint the generator keeps clear. <see cref="Position"/> is world X/Z and <see cref="Yaw"/> is degrees about up.
    /// </summary>
    public readonly struct MarshObstacle
    {
        public readonly MarshObstacleKind Kind;
        public readonly Vector2 Position;
        public readonly float Yaw;
        public readonly float Size;

        public MarshObstacle(MarshObstacleKind kind, Vector2 position, float yaw, float size)
        {
            Kind = kind;
            Position = position;
            Yaw = yaw;
            Size = size;
        }

        public float Radius => Size * 0.5f;
    }
}
