using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using UnityEditor;
using UnityEngine;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Makes the two adult fighting profiles (Resources/Combat/DragonflyCombatProfile and MothCombatProfile) with each
    /// species' starting numbers. An existing asset is left as tuned.
    /// </summary>
    public static class SpeciesCombatProfileBuilder
    {
        private const string Folder = "Assets/Resources/" + SpeciesCombatProfile.ResourceFolder;

        [MenuItem("Dragonfly Hunter/Build Species Combat Profiles")]
        public static void Build()
        {
            SceneBuildUtils.EnsureFolder(Folder);
            Make(SpeciesId.Dragonfly);
            Make(SpeciesId.Moth);
            AssetDatabase.SaveAssets();
            Debug.Log("Dragonfly Hunter: species combat profiles in " + Folder + ". Tune them there.");
        }

        private static void Make(SpeciesId species)
        {
            string path = Folder + "/" + SpeciesCombatProfile.ResourceName(species) + ".asset";
            if (AssetDatabase.LoadAssetAtPath<SpeciesCombatProfile>(path) != null) return;
            var profile = ScriptableObject.CreateInstance<SpeciesCombatProfile>();
            profile.UseDefaultsFor(species);
            AssetDatabase.CreateAsset(profile, path);
        }
    }
}
