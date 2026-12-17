using DragonflyHunter.Core;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Sets up style B's rendering assets: the palette (Resources/MarshPalette), the haze material and its full-screen
    /// pass on the PC renderer, deeper SSAO and the warm, hard sun shadows. Safe to run again: it finds what is already
    /// there and only tunes it.
    /// </summary>
    public static class StyleBAssetsBuilder
    {
        private const string PalettePath = "Assets/Resources/MarshPalette.asset";
        private const string HazeMaterialPath = SceneBuildUtils.MaterialFolder + "/MarshHaze.mat";
        private const string RendererPath = "Assets/Settings/PC_Renderer.asset";
        private const string PipelinePath = "Assets/Settings/PC_RPAsset.asset";
        private const string HazeFeatureName = "MarshHaze";

        [MenuItem("Dragonfly Hunter/Build Style B Assets")]
        public static void Build()
        {
            EnsurePalette();
            Material haze = EnsureHazeMaterial();
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (renderer != null)
            {
                EnsureHazePass(renderer, haze);
                TuneAmbientOcclusion(renderer);
            }
            TuneShadows();
            AssetDatabase.SaveAssets();
            Debug.Log("Dragonfly Hunter: style B assets ready (palette, haze pass, SSAO, shadows).");
        }

        private static void EnsurePalette()
        {
            if (AssetDatabase.LoadAssetAtPath<MarshPalette>(PalettePath) != null) return;
            AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<MarshPalette>(), PalettePath);
        }

        private static Material EnsureHazeMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(HazeMaterialPath);
            if (material != null) return material;
            material = new Material(Shader.Find("DragonflyHunter/MarshHaze")) { name = "MarshHaze" };
            AssetDatabase.CreateAsset(material, HazeMaterialPath);
            return material;
        }

        /// <summary>The haze draws before post-processing, so bloom and tonemapping treat it like the rest of the scene.</summary>
        private static void EnsureHazePass(UniversalRendererData renderer, Material haze)
        {
            FullScreenPassRendererFeature feature = null;
            foreach (ScriptableRendererFeature existing in renderer.rendererFeatures)
                if (existing is FullScreenPassRendererFeature f && existing.name == HazeFeatureName) feature = f;
            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                feature.name = HazeFeatureName;
                AssetDatabase.AddObjectToAsset(feature, renderer);
                renderer.rendererFeatures.Add(feature);
                if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long id))
                {
                    var so = new SerializedObject(renderer);
                    SerializedProperty map = so.FindProperty("m_RendererFeatureMap");
                    map.arraySize++;
                    map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            feature.passMaterial = haze;
            feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingPostProcessing;
            feature.requirements = ScriptableRenderPassInput.Depth;
            feature.fetchColorBuffer = false;
            feature.SetActive(true);
            EditorUtility.SetDirty(feature);
            EditorUtility.SetDirty(renderer);
        }

        /// <summary>Deeper, wider contact shadows: the soft dark bases of the concepts' reed beds and rocks.</summary>
        private static void TuneAmbientOcclusion(UniversalRendererData renderer)
        {
            foreach (ScriptableRendererFeature feature in renderer.rendererFeatures)
            {
                if (feature == null || feature.GetType().Name != "ScreenSpaceAmbientOcclusion") continue;
                var so = new SerializedObject(feature);
                so.FindProperty("m_Settings.Intensity").floatValue = 1.1f;
                so.FindProperty("m_Settings.Radius").floatValue = 0.6f;
                so.FindProperty("m_Settings.DirectLightingStrength").floatValue = 0.4f;
                so.FindProperty("m_Settings.Falloff").floatValue = 60f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }

        /// <summary>A shorter shadow reach keeps the sun's shadows sharp and dark close up, where the bugs fly.</summary>
        private static void TuneShadows()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline == null) return;
            pipeline.shadowDistance = 45f;
            pipeline.shadowCascadeCount = 4;
            EditorUtility.SetDirty(pipeline);
        }
    }
}
