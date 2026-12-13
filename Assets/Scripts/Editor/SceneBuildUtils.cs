using System.Collections.Generic;
using System.IO;
using DragonflyHunter.Adult;
using DragonflyHunter.Nymph;
using DragonflyHunter.UI;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace DragonflyHunter.EditorTools
{
    /// <summary>Shared helpers for the editor scripts that build greybox test scenes.</summary>
    public static class SceneBuildUtils
    {
        public const string MaterialFolder = "Assets/Art/Materials";
        public const string PrefabFolder = "Assets/Prefabs";

        /// <summary>Creates or updates a lit material asset. Pass unlit for markers and effects.</summary>
        public static Material MakeMaterial(string name, Color color, bool unlit = false)
        {
            EnsureFolder(MaterialFolder);
            string path = $"{MaterialFolder}/{name}.mat";
            Shader shader = unlit
                ? Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color")
                : Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            mat.color = color;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>A lit material with metallic and smoothness set, for shells, scales and other standout surfaces.</summary>
        public static Material MakeShinyMaterial(string name, Color color, float metallic, float smoothness)
        {
            Material mat = MakeMaterial(name, color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>A lit material that also glows with the given HDR emission colour.</summary>
        public static Material MakeGlowMaterial(string name, Color color, Color emission)
        {
            Material mat = MakeMaterial(name, color);
            mat.EnableKeyword("_EMISSION");
            mat.SetColor("_EmissionColor", emission);
            mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        /// <summary>A primitive used only for looks: its collider is removed.</summary>
        public static GameObject Visual(PrimitiveType type, Transform parent, Material mat, string name = null)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            if (name != null) go.name = name;
            go.transform.SetParent(parent, false);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        public static void SetRef(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void SetRefArray(Object target, string field, IList<Transform> values)
        {
            var so = new SerializedObject(target);
            SerializedProperty arr = so.FindProperty(field);
            arr.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        public static void AddSceneToBuildSettings(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Exists(s => s.path == path)) return;
            scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        /// <summary>
        /// Adds the threat presenter and a global volume. The presenter builds the volume profile
        /// at play time, so this does not write a profile asset.
        /// </summary>
        public static void AttachThreatFeedback(GameObject systems, Camera camera, TopDownCamera topDown, ChaseCamera chase)
        {
            if (camera != null)
                camera.GetUniversalAdditionalCameraData().renderPostProcessing = true;

            var feedback = systems.AddComponent<ThreatFeedback>();
            Volume volume = CreateThreatVolume();
            volume.transform.SetParent(systems.transform, false);
            SetRef(feedback, "volume", volume);
            if (topDown != null) SetRef(feedback, "topDownCamera", topDown);
            if (chase != null) SetRef(feedback, "chaseCamera", chase);
        }

        public static Volume CreateThreatVolume()
        {
            var go = new GameObject("ThreatVolume");
            var volume = go.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 100f;
            volume.weight = 1f;
            return volume;
        }
    }
}
