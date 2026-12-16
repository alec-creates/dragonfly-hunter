using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// One lily pad floating on pond <see cref="PondIndex"/>. <see cref="Position"/> is the pad's centre in world space,
    /// just above that pond's water; <see cref="Yaw"/> turns its notch, in degrees about up.
    /// </summary>
    public readonly struct MarshLilyPad
    {
        public readonly int PondIndex;
        public readonly Vector3 Position;
        public readonly float Radius;
        public readonly float Yaw;
        public readonly bool IsDark;
        public readonly bool HasFlower;

        public MarshLilyPad(int pondIndex, Vector3 position, float radius, float yaw, bool isDark, bool hasFlower)
        {
            PondIndex = pondIndex;
            Position = position;
            Radius = radius;
            Yaw = yaw;
            IsDark = isDark;
            HasFlower = hasFlower;
        }
    }
}
