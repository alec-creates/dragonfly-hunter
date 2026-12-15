using DragonflyHunter.Networking;
using UnityEditor;
using UnityEngine;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Makes the hit feedback tuning asset (Resources/HitFeedbackSettings) and its two particle materials, keeping
    /// any values already tuned on an existing asset. The materials hang off the asset so builds include them.
    /// </summary>
    public static class HitFeedbackSettingsBuilder
    {
        private const string AssetPath = "Assets/Resources/" + HitFeedbackSettings.ResourcePath + ".asset";
        private const string SoftDotPath = ProceduralAssets.TextureFolder + "/SoftDot.png";

        [MenuItem("Dragonfly Hunter/Build Hit Feedback Settings")]
        public static void Build()
        {
            SceneBuildUtils.EnsureFolder("Assets/Resources");
            var settings = AssetDatabase.LoadAssetAtPath<HitFeedbackSettings>(AssetPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<HitFeedbackSettings>();
                AssetDatabase.CreateAsset(settings, AssetPath);
            }

            Texture2D dot = AssetDatabase.LoadAssetAtPath<Texture2D>(SoftDotPath);
            if (dot == null) dot = MarshFx.SoftDot;
            Material fleck = MarshFx.ParticleMaterial("HitFleck", dot, Color.white, additive: false);
            Material spark = MarshFx.ParticleMaterial("HitSpark", dot, Color.white, additive: true);

            SceneBuildUtils.SetRef(settings, "fleckMaterial", fleck);
            SceneBuildUtils.SetRef(settings, "sparkMaterial", spark);
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            Debug.Log("Dragonfly Hunter: hit feedback settings at " + AssetPath + ". Tune them there.");
        }
    }
}
