using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The body at one point along a <see cref="BodySpine"/>: the spine's centre, its frame (tangent points toward the
    /// head, up and right span the cross-section, twist already applied) and the elliptical cross-section radii.
    /// </summary>
    public readonly struct BodySpineSample
    {
        public readonly Vector3 Center;
        public readonly Vector3 Tangent;
        public readonly Vector3 Up;
        public readonly Vector3 Right;
        public readonly float RadiusX;
        public readonly float RadiusY;

        public BodySpineSample(Vector3 center, Vector3 tangent, Vector3 up, Vector3 right, float radiusX, float radiusY)
        {
            Center = center;
            Tangent = tangent;
            Up = up;
            Right = right;
            RadiusX = radiusX;
            RadiusY = radiusY;
        }
    }
}
