using System.IO;
using System.Reflection;
using DragonflyHunter.Core;
using UnityEditor;
using UnityEngine;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// The four <see cref="NpcAiProfile"/> assets, one per <see cref="NpcBugKind"/>, filled with the profile's own
    /// "Load Defaults For Kind" so they start equal to <see cref="NpcAiTuning.CreateDefault"/>. Existing assets keep
    /// their tuned numbers. The Marsh Run builder hands each NPC habitat its species' profile.
    /// </summary>
    public static class NpcAiProfileAssets
    {
        private const string Folder = "Assets/Settings/NpcAi";

        private static readonly NpcBugKind[] Kinds =
            { NpcBugKind.Fly, NpcBugKind.Moth, NpcBugKind.Dragonfly, NpcBugKind.PrayingMantis };

        [MenuItem("Dragonfly Hunter/Build NPC AI Profiles")]
        public static void BuildAll()
        {
            foreach (NpcBugKind kind in Kinds) Ensure(kind);
            AssetDatabase.SaveAssets();
        }

        /// <summary>The profile for <paramref name="species"/>' NPCs, created with the kind's defaults if missing.</summary>
        public static NpcAiProfile For(SpeciesId species) => Ensure(NpcFoodWeb.KindOf(species));

        private static string PathFor(NpcBugKind kind) => Folder + "/NpcAi_" + kind + ".asset";

        private static NpcAiProfile Ensure(NpcBugKind kind)
        {
            string path = PathFor(kind);
            var existing = AssetDatabase.LoadAssetAtPath<NpcAiProfile>(path);
            if (existing != null) return existing;

            Directory.CreateDirectory(Folder);
            var profile = ScriptableObject.CreateInstance<NpcAiProfile>();
            var so = new SerializedObject(profile);
            so.FindProperty("kind").enumValueIndex = (int)kind;
            so.ApplyModifiedPropertiesWithoutUndo();
            // The same code the Inspector's context menu runs, so the asset matches what a person would make by hand.
            MethodInfo loadDefaults = typeof(NpcAiProfile).GetMethod("LoadDefaultsForKind", BindingFlags.Instance | BindingFlags.NonPublic);
            loadDefaults.Invoke(profile, null);
            AssetDatabase.CreateAsset(profile, path);
            return profile;
        }
    }
}
