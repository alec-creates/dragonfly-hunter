namespace DragonflyHunter.Core
{
    /// <summary>The kinds of marsh food that grow back after being eaten. Each has its own regrowth tuning.</summary>
    public enum FoodKind
    {
        /// <summary>A nectar flower an adult moth sips from.</summary>
        Nectar = 0,
        /// <summary>A leaf the moth larva eats in the meadow grass.</summary>
        Leaf = 1,
        /// <summary>A fly (or a rare prey carrier) from a fly spawner.</summary>
        Fly = 2,
    }
}
