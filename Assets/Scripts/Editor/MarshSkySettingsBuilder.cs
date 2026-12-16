using DragonflyHunter.Core;
using UnityEditor;
using UnityEngine;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Makes the sky and horizon tuning asset (Resources/MarshSkySettings), keeping any values already tuned on an
    /// existing asset, and points it at its two shaders so builds include them.
    /// </summary>
    public static class MarshSkySettingsBuilder
    {
        private const string AssetPath = "Assets/Resources/" + MarshSkySettings.ResourcePath + ".asset";

        [MenuItem("Dragonfly Hunter/Build Marsh Sky Settings")]
        public static void Build()
        {
            SceneBuildUtils.EnsureFolder("Assets/Resources");
            var settings = AssetDatabase.LoadAssetAtPath<MarshSkySettings>(AssetPath);
            if (settings == null)
            {
                settings = ScriptableObject.CreateInstance<MarshSkySettings>();
                AssetDatabase.CreateAsset(settings, AssetPath);
            }

            SceneBuildUtils.SetRef(settings, "skyShader", Shader.Find("DragonflyHunter/MarshSky"));
            SceneBuildUtils.SetRef(settings, "silhouetteShader", Shader.Find("DragonflyHunter/HorizonSilhouette"));
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssets();
            Debug.Log("Dragonfly Hunter: marsh sky settings at " + AssetPath + ". Tune them there (live in Play mode).");
        }
    }
}
