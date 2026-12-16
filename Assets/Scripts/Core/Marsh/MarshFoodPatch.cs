using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// A patch of nectar flowers or larva leaves: <see cref="Count"/> items scattered within <see cref="Radius"/> of
    /// <see cref="Center"/> (world X/Z). Only <see cref="FoodKind.Nectar"/> and <see cref="FoodKind.Leaf"/> are used.
    /// </summary>
    public readonly struct MarshFoodPatch
    {
        public readonly FoodKind Kind;
        public readonly Vector2 Center;
        public readonly float Radius;
        public readonly int Count;

        public MarshFoodPatch(FoodKind kind, Vector2 center, float radius, int count)
        {
            Kind = kind;
            Center = center;
            Radius = radius;
            Count = count;
        }
    }
}
