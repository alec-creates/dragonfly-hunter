using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>A player start on land. <see cref="Position"/> is world X/Z; <see cref="Yaw"/> faces the map centre, in degrees.</summary>
    public readonly struct MarshPlayerSpawn
    {
        public readonly Vector2 Position;
        public readonly float Yaw;

        public MarshPlayerSpawn(Vector2 position, float yaw)
        {
            Position = position;
            Yaw = yaw;
        }
    }
}
