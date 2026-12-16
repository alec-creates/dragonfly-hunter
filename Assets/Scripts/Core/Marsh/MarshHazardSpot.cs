using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>Where one hazard plant grows. <see cref="Position"/> is world X/Z and <see cref="Yaw"/> is degrees about up.</summary>
    public readonly struct MarshHazardSpot
    {
        public readonly HazardLook Plant;
        public readonly Vector2 Position;
        public readonly float Yaw;

        public MarshHazardSpot(HazardLook plant, Vector2 position, float yaw)
        {
            Plant = plant;
            Position = position;
            Yaw = yaw;
        }
    }
}
