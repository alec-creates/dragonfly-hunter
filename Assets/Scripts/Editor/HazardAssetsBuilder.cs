using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEditor;
using UnityEngine;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Makes the four marsh hazard plants (Resources/Hazards/Thornbush, Sundew, SnapTrap, BroadFern), the food regrowth
    /// settings (Resources/FoodRegrowthSettings), and scatters the plants through the marsh into
    /// Resources/Hazards/MarshHazardLayout. Existing plant and food assets keep their tuning; the layout is scattered
    /// again each run (fixed seed, so the same spots unless the counts or rules here change). Nothing in a scene changes:
    /// the plants grow at runtime from the layout.
    /// </summary>
    public static class HazardAssetsBuilder
    {
        private const string Folder = "Assets/Resources/" + HazardPlant.ResourceFolder;
        private const string FoodPath = "Assets/Resources/" + FoodRegrowthSettings.ResourcePath + ".asset";
        private const string LayoutPath = "Assets/Resources/" + MarshHazardLayout.ResourcePath + ".asset";

        // A tasteful handful of each over the whole marsh (about 80 by 220 metres), so it still feels peaceful.
        private const int Thornbushes = 7;
        private const int Sundews = 7;
        private const int SnapTraps = 5;
        private const int FernsAtMeadow = 4;
        private const int FernsElsewhere = 5;
        private const float Spacing = 7f;

        [MenuItem("Dragonfly Hunter/Build Hazard Plants and Food Settings")]
        public static void Build()
        {
            SceneBuildUtils.EnsureFolder(Folder);
            HazardPlant thorn = Make("Thornbush", HazardLook.Thornbush);
            HazardPlant sundew = Make("Sundew", HazardLook.Sundew);
            HazardPlant trap = Make("SnapTrap", HazardLook.SnapTrap);
            HazardPlant fern = Make("BroadFern", HazardLook.BroadFern);

            if (AssetDatabase.LoadAssetAtPath<FoodRegrowthSettings>(FoodPath) == null)
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<FoodRegrowthSettings>(), FoodPath);

            var layout = AssetDatabase.LoadAssetAtPath<MarshHazardLayout>(LayoutPath);
            if (layout == null)
            {
                layout = ScriptableObject.CreateInstance<MarshHazardLayout>();
                AssetDatabase.CreateAsset(layout, LayoutPath);
            }
            layout.Set("MarshRun", Scatter(thorn, sundew, trap, fern));
            EditorUtility.SetDirty(layout);
            AssetDatabase.SaveAssets();
            Debug.Log($"Dragonfly Hunter: hazard plants in {Folder}, {layout.Placements.Count} placed in the marsh layout, food settings at {FoodPath}.");
        }

        private static HazardPlant Make(string name, HazardLook look)
        {
            string path = Folder + "/" + name + ".asset";
            var plant = AssetDatabase.LoadAssetAtPath<HazardPlant>(path);
            if (plant != null) return plant;
            plant = ScriptableObject.CreateInstance<HazardPlant>();
            plant.UseDefaultsFor(look);
            AssetDatabase.CreateAsset(plant, path);
            return plant;
        }

        private static List<MarshHazardLayout.Placement> Scatter(HazardPlant thorn, HazardPlant sundew, HazardPlant trap, HazardPlant fern)
        {
            var rng = new System.Random(2612);
            var list = new List<MarshHazardLayout.Placement>();

            // Sundews at the boggy edges of the water.
            Place(list, rng, sundew, Sundews, (x, z) =>
            {
                float water = MarshLayout.DistanceToWater(x, z);
                return water > 1.2f && water < 3.5f && Open(x, z);
            });
            // Thornbushes in the dry open ground between.
            Place(list, rng, thorn, Thornbushes, (x, z) => MarshLayout.DistanceToWater(x, z) > 4f && Open(x, z));
            // Snap traps out in the open, well away from where lives begin.
            Place(list, rng, trap, SnapTraps, (x, z) =>
                MarshLayout.DistanceToWater(x, z) > 3f && Open(x, z) && FromBirthPond(x, z) > 40f);
            // Broad ferns ring the moth meadow (a moth's nearest hiding place), and a few grow in damp spots elsewhere.
            Place(list, rng, fern, FernsAtMeadow, (x, z) =>
                MarshLayout.InMeadow(x, z, 4.5f) && !MarshLayout.InMeadow(x, z, 1.5f) && Inside(x, z) && MarshLayout.DistanceToWater(x, z) > 1.5f);
            Place(list, rng, fern, FernsElsewhere, (x, z) =>
            {
                float water = MarshLayout.DistanceToWater(x, z);
                return water > 2f && water < 7f && Open(x, z);
            });
            return list;
        }

        private static void Place(List<MarshHazardLayout.Placement> list, System.Random rng, HazardPlant plant, int count,
            System.Func<float, float, bool> fits)
        {
            int placed = 0;
            for (int attempt = 0; attempt < 4000 && placed < count; attempt++)
            {
                float x = ((float)rng.NextDouble() * 2f - 1f) * (MarshLayout.HalfWidth - 4f);
                float z = ((float)rng.NextDouble() * 2f - 1f) * (MarshLayout.HalfLength - 6f);
                if (!fits(x, z) || Crowded(list, x, z)) continue;
                list.Add(new MarshHazardLayout.Placement
                {
                    plant = plant,
                    position = new Vector3(x, MarshLayout.GroundHeight(x, z), z),
                    yaw = (float)rng.NextDouble() * 360f,
                    scale = 0.9f + (float)rng.NextDouble() * 0.25f,
                });
                placed++;
            }
            if (placed < count) Debug.LogWarning($"Dragonfly Hunter: only found room for {placed} of {count} {plant.DisplayName}.");
        }

        /// <summary>Open marsh floor: inside the edges, off the meadow and mantis reeds, clear of landmarks and the birth pond.</summary>
        private static bool Open(float x, float z)
        {
            if (!Inside(x, z) || MarshLayout.InMeadow(x, z, 3f) || MarshLayout.InMantisThicket(x, z, 1f)) return false;
            if (FromBirthPond(x, z) < MarshLayout.BirthPondDiameter * 0.5f + 12f) return false;
            return !Near(x, z, MarshLayout.FallenLog, 7f) && !Near(x, z, MarshLayout.BigRock, 6f) && !Near(x, z, MarshLayout.DeadTree, 6f);
        }

        private static bool Inside(float x, float z) =>
            Mathf.Abs(x) < MarshLayout.HalfWidth - 4f && Mathf.Abs(z) < MarshLayout.HalfLength - 6f;

        private static float FromBirthPond(float x, float z) =>
            new Vector2(x - MarshLayout.BirthPond.x, z - MarshLayout.BirthPond.z).magnitude;

        private static bool Near(float x, float z, Vector3 point, float radius) =>
            new Vector2(x - point.x, z - point.z).sqrMagnitude < radius * radius;

        private static bool Crowded(List<MarshHazardLayout.Placement> list, float x, float z)
        {
            for (int i = 0; i < list.Count; i++)
            {
                Vector3 p = list[i].position;
                if (new Vector2(p.x - x, p.z - z).sqrMagnitude < Spacing * Spacing) return true;
            }
            return false;
        }
    }
}
