using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// One broad-leaf plant by pond <see cref="PondIndex"/>. <see cref="Position"/> is world X/Z; <see cref="Size"/> scales
    /// the plant and its shelter (<see cref="MarshShelters"/>); <see cref="Yaw"/> turns it, in degrees about up.
    /// </summary>
    public readonly struct MarshShelterPlant
    {
        public readonly MarshShelterPlantKind Kind;
        public readonly int PondIndex;
        public readonly Vector2 Position;
        public readonly float Yaw;
        public readonly float Size;

        public MarshShelterPlant(MarshShelterPlantKind kind, int pondIndex, Vector2 position, float yaw, float size)
        {
            Kind = kind;
            PondIndex = pondIndex;
            Position = position;
            Yaw = yaw;
            Size = size;
        }
    }
}
