using DragonflyHunter.Core;
using UnityEditor;
using UnityEngine;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Makes the four marsh hazard plants (Resources/Hazards/Thornbush, Sundew, SnapTrap, BroadFern) and the food
    /// regrowth settings (Resources/FoodRegrowthSettings). Existing assets keep their tuning. Where the plants grow is
    /// decided per seed by the marsh generator (<see cref="MarshGenerator"/>), so nothing is placed here and nothing in a
    /// scene changes.
    /// </summary>
    public static class HazardAssetsBuilder
    {
        private const string Folder = "Assets/Resources/" + HazardPlant.ResourceFolder;
        private const string FoodPath = "Assets/Resources/" + FoodRegrowthSettings.ResourcePath + ".asset";

        [MenuItem("Dragonfly Hunter/Build Hazard Plants and Food Settings")]
        public static void Build()
        {
            SceneBuildUtils.EnsureFolder(Folder);
            Make("Thornbush", HazardLook.Thornbush);
            Make("Sundew", HazardLook.Sundew);
            Make("SnapTrap", HazardLook.SnapTrap);
            Make("BroadFern", HazardLook.BroadFern);

            if (AssetDatabase.LoadAssetAtPath<FoodRegrowthSettings>(FoodPath) == null)
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<FoodRegrowthSettings>(), FoodPath);
            AssetDatabase.SaveAssets();
            Debug.Log($"Dragonfly Hunter: hazard plants in {Folder}, food settings at {FoodPath}.");
        }

        private static void Make(string name, HazardLook look)
        {
            string path = Folder + "/" + name + ".asset";
            if (AssetDatabase.LoadAssetAtPath<HazardPlant>(path) != null) return;
            var plant = ScriptableObject.CreateInstance<HazardPlant>();
            plant.UseDefaultsFor(look);
            AssetDatabase.CreateAsset(plant, path);
        }
    }
}
