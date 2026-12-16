using System;

namespace DragonflyHunter.Core
{
    /// <summary>A point on the marsh plane (X and Z). Height does not matter to territory and patrol rules.</summary>
    public readonly struct NpcPlanePoint
    {
        public readonly float X;
        public readonly float Z;

        public NpcPlanePoint(float x, float z)
        {
            X = x;
            Z = z;
        }

        public bool IsFinite => NpcAiMath.IsFinite(X) && NpcAiMath.IsFinite(Z);

        public float SqrDistanceTo(NpcPlanePoint other)
        {
            float dx = other.X - X;
            float dz = other.Z - Z;
            return dx * dx + dz * dz;
        }

        public float DistanceTo(NpcPlanePoint other) => MathF.Sqrt(SqrDistanceTo(other));

        /// <summary>Unit XZ direction (Y = 0) from this point to <paramref name="other"/>; false when they coincide or are non-finite.</summary>
        public bool DirectionTo(NpcPlanePoint other, out NpcDirection direction)
        {
            return NpcDirection.TryUnit(other.X - X, 0f, other.Z - Z, out direction);
        }
    }
}
