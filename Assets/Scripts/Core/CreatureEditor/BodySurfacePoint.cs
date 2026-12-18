using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>A point on a creature's lofted body surface with its outward normal and the spine direction there.</summary>
    public readonly struct BodySurfacePoint
    {
        public readonly Vector3 Position;
        public readonly Vector3 Normal;
        public readonly Vector3 Tangent;

        public BodySurfacePoint(Vector3 position, Vector3 normal, Vector3 tangent)
        {
            Position = position;
            Normal = normal;
            Tangent = tangent;
        }
    }
}
