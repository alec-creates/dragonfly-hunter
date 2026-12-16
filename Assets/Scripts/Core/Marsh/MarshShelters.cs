using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The dry space under the marsh's broad leaves: how big each shelter plant's canopy is and where it sits, and which
    /// lily pads are big enough to shelter a small bug. Pure geometry from the layout, so every machine agrees.
    /// </summary>
    public static class MarshShelters
    {
        // A skunk cabbage's leaves arch up to about 0.85 m and spread about 0.8 m, at size 1.
        public const float SkunkCabbageHeight = 0.85f;
        public const float SkunkCabbageRadius = 0.8f;
        // Arrowhead blades stand about 0.75 m out of the water and reach about 0.65 m out, at size 1.
        public const float ArrowheadHeight = 0.75f;
        public const float ArrowheadRadius = 0.65f;
        // The dry space reaches a little below the plant's base, so a bug skimming the ground or water still counts.
        private const float BelowBase = 0.2f;

        /// <summary>Top of the leaves above the plant's base, in metres.</summary>
        public static float CanopyHeight(MarshShelterPlantKind kind, float size) =>
            (kind == MarshShelterPlantKind.Arrowhead ? ArrowheadHeight : SkunkCabbageHeight) * Mathf.Max(0f, size);

        /// <summary>How far the leaves reach out from the plant's centre, in metres.</summary>
        public static float CanopyRadius(MarshShelterPlantKind kind, float size) =>
            (kind == MarshShelterPlantKind.Arrowhead ? ArrowheadRadius : SkunkCabbageRadius) * Mathf.Max(0f, size);

        /// <summary>Where the plant stands: the ground for a skunk cabbage, its pond's water for an arrowhead.</summary>
        public static float BaseHeight(MarshLayout layout, MarshShelterPlant plant)
        {
            if (plant.Kind == MarshShelterPlantKind.Arrowhead && plant.PondIndex >= 0 && plant.PondIndex < layout.Ponds.Count)
                return MarshLayoutQueries.WaterLevel(layout, layout.Ponds[plant.PondIndex]);
            return MarshLayoutQueries.GroundAt(layout, plant.Position);
        }

        /// <summary>The dry space under a plant standing at <paramref name="baseHeight"/>.</summary>
        public static ShelterZone ForPlant(MarshShelterPlant plant, float baseHeight)
        {
            float height = CanopyHeight(plant.Kind, plant.Size);
            var canopy = new Vector3(plant.Position.x, baseHeight + height, plant.Position.y);
            return new ShelterZone(canopy, CanopyRadius(plant.Kind, plant.Size), height + BelowBase);
        }

        /// <summary>
        /// The low space over a lily pad of at least <paramref name="minRadius"/>, up to <paramref name="height"/> above
        /// it: a small bug hugging a big pad is in its lee and under its curled rim. False for a smaller pad.
        /// </summary>
        public static bool ForLilyPad(MarshLilyPad pad, float minRadius, float height, out ShelterZone zone)
        {
            zone = default;
            if (pad.Radius < minRadius || height <= 0f) return false;
            zone = new ShelterZone(pad.Position + Vector3.up * height, pad.Radius, height + BelowBase);
            return true;
        }
    }
}
