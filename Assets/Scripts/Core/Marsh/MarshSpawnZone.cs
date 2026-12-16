using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>A round area NPC bugs may appear in, on land and away from player spawns. <see cref="Center"/> is world X/Z.</summary>
    public readonly struct MarshSpawnZone
    {
        public readonly Vector2 Center;
        public readonly float Radius;

        public MarshSpawnZone(Vector2 center, float radius)
        {
            Center = center;
            Radius = radius;
        }
    }
}
