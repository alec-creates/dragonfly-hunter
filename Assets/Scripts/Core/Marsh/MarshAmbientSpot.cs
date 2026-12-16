using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>A world-space spot for one piece of ambient life: a firefly swarm, a gnat cloud, or a sunbeam's foot.</summary>
    public readonly struct MarshAmbientSpot
    {
        public readonly Vector3 Position;

        public MarshAmbientSpot(Vector3 position)
        {
            Position = position;
        }
    }
}
