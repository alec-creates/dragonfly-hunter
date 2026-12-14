using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// A direction in world space, without a Unity vector type.
    /// X and Z are the marsh plane. Y is up. Wander headings leave Y at 0; a forage bearing may use it.
    /// </summary>
    public readonly struct NpcDirection
    {
        public readonly float X;
        public readonly float Y;
        public readonly float Z;

        public NpcDirection(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }

        public static NpcDirection Zero => default;

        public float SqrMagnitude => X * X + Y * Y + Z * Z;

        public bool IsFinite =>
            !float.IsNaN(X) && !float.IsNaN(Y) && !float.IsNaN(Z)
            && !float.IsInfinity(X) && !float.IsInfinity(Y) && !float.IsInfinity(Z);

        public NpcDirection Negated => new NpcDirection(-X, -Y, -Z);

        /// <summary>Unit direction, or false when the input is zero or non-finite.</summary>
        public static bool TryUnit(float x, float y, float z, out NpcDirection direction)
        {
            if (float.IsNaN(x) || float.IsNaN(y) || float.IsNaN(z)
                || float.IsInfinity(x) || float.IsInfinity(y) || float.IsInfinity(z))
            {
                direction = default;
                return false;
            }

            float sqr = x * x + y * y + z * z;
            // A near-zero vector cannot be normalized without producing garbage.
            if (sqr < 1e-8f)
            {
                direction = default;
                return false;
            }

            float inv = 1f / MathF.Sqrt(sqr);
            direction = new NpcDirection(x * inv, y * inv, z * inv);
            return true;
        }

        /// <summary>
        /// Stable horizontal heading when two bugs overlap and neither has a usable direction.
        /// The same pair of ids always separates the same way.
        /// </summary>
        public static NpcDirection FromIds(int selfId, int otherId)
        {
            unchecked
            {
                uint hash = (uint)selfId * 2246822519u ^ (uint)otherId * 3266489917u;
                hash ^= hash >> 16;
                hash *= 0x7FEB352Du;
                hash ^= hash >> 15;
                float angle = (hash & 0xFFFF) * (MathF.PI * 2f / 65536f);
                return new NpcDirection(MathF.Cos(angle), 0f, MathF.Sin(angle));
            }
        }
    }
}
