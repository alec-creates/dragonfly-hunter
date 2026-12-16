using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>One cluster of glowing fungus or bulb plants. <see cref="Position"/> is world space, on the ground or a log.</summary>
    public readonly struct MarshGlowSpot
    {
        public readonly Vector3 Position;
        public readonly MarshGlowKind Kind;

        public MarshGlowSpot(Vector3 position, MarshGlowKind kind)
        {
            Position = position;
            Kind = kind;
        }
    }
}
