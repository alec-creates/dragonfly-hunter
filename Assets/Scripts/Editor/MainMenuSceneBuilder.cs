using System.Collections.Generic;
using System.IO;
using DragonflyHunter.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using static DragonflyHunter.EditorTools.SceneBuildUtils;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Builds the main menu: renders a still of the marsh, blurs and darkens it for the menu backdrop, renders a
    /// silhouette of each species from its NPC prefab for the Species Select cards, saves Assets/Scenes/MainMenu.unity,
    /// and puts it first in Build Settings with MarshRun second. Build the marsh scene and NPC prefabs first.
    /// </summary>
    public static class MainMenuSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/MainMenu.unity";
        public const string MarshScenePath = "Assets/Scenes/MarshRun.unity";
        private const string BackdropPath = "Assets/Art/UI/MenuBackdrop.png";
        private const string SpeciesFolder = "Assets/Resources/UI/Species";

        private const int RenderWidth = 1600;
        private const int RenderHeight = 900;
        private const int BackdropWidth = 800;
        private const int BackdropHeight = 450;
        private const int SilhouetteWidth = 512;
        private const int SilhouetteHeight = 256;

        [MenuItem("Dragonfly Hunter/Build Main Menu Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EnsureFolder("Assets/Art/UI");
            EnsureFolder(SpeciesFolder);

            Texture2D backdrop = RenderBackdrop();
            RenderSilhouettes();

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var camGo = new GameObject("Menu Camera");
            Camera cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = UiTheme.Ink;
            cam.cullingMask = 0; // the menu is all IMGUI over a still
            camGo.AddComponent<AudioListener>();

            var menu = new GameObject("MainMenu").AddComponent<MainMenu>();
            SetRef(menu, "backdrop", backdrop);

            EditorSceneManager.SaveScene(scene, ScenePath);
            PutMenuFirst();
            AssetDatabase.SaveAssets();
            Debug.Log("Dragonfly Hunter: built " + ScenePath + " and put it first in Build Settings, with MarshRun second.");
        }

        /// <summary>Build Settings: MainMenu, then MarshRun, then every other scene in its old order.</summary>
        public static void PutMenuFirst()
        {
            var ordered = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(ScenePath, true),
                new EditorBuildSettingsScene(MarshScenePath, true),
            };
            foreach (EditorBuildSettingsScene scene in EditorBuildSettings.scenes)
            {
                if (scene.path == ScenePath || scene.path == MarshScenePath) continue;
                ordered.Add(scene);
            }
            EditorBuildSettings.scenes = ordered.ToArray();
        }

        // ---------- Backdrop ----------

        /// <summary>The marsh from above the birth pond, looking north up the route, softened and darkened.</summary>
        private static Texture2D RenderBackdrop()
        {
            EditorSceneManager.OpenScene(MarshScenePath, OpenSceneMode.Single);
            var camGo = new GameObject("BackdropCamera");
            Camera cam = camGo.AddComponent<Camera>();
            cam.transform.position = new Vector3(-6f, 9f, -104f);
            cam.transform.rotation = Quaternion.Euler(14f, 8f, 0f);
            cam.fieldOfView = 60f;
            cam.farClipPlane = 600f;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.backgroundColor = new Color(0.55f, 0.62f, 0.62f);

            Color[] pixels = Render(cam, RenderWidth, RenderHeight);
            Object.DestroyImmediate(camGo);

            Color[] small = Downsample(pixels, RenderWidth, RenderHeight, 2);
            int w = RenderWidth / 2, h = RenderHeight / 2;
            for (int pass = 0; pass < 3; pass++) small = BoxBlur(small, w, h, 4);
            for (int i = 0; i < small.Length; i++)
            {
                Color c = small[i];
                float grey = c.grayscale;
                c = Color.Lerp(c, new Color(grey, grey, grey), 0.25f); // a little less saturated
                c = Color.Lerp(c, UiTheme.Ink, 0.35f) * 0.8f;           // darker, and pulled toward the theme
                c.a = 1f;
                small[i] = c;
            }
            return SavePng(BackdropPath, small, w, h, alpha: false);
        }

        // ---------- Species silhouettes ----------

        private static void RenderSilhouettes()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Material black = new Material(Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color")) { color = Color.black };
            black.SetColor("_BaseColor", Color.black);

            // Dragonfly and moth from above with wings spread; the mantis from the side. Heads point right.
            RenderSilhouette(scene, "NpcDragonfly", "Dragonfly", black, topDown: true);
            RenderSilhouette(scene, "NpcMoth", "Moth", black, topDown: true);
            RenderSilhouette(scene, "NpcMantis", "PrayingMantis", black, topDown: false);
            Object.DestroyImmediate(black);
        }

        private static void RenderSilhouette(Scene scene, string prefabName, string fileName, Material black, bool topDown)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabFolder + "/" + prefabName + ".prefab");
            if (prefab == null)
            {
                Debug.LogWarning("Main menu builder: no prefab " + prefabName + "; its species card shows no art.");
                return;
            }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);

            Bounds bounds = default;
            bool any = false;
            foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy || r is ParticleSystemRenderer || r is TrailRenderer || r is LineRenderer)
                {
                    r.enabled = false;
                    continue;
                }
                var mats = new Material[r.sharedMaterials.Length];
                for (int i = 0; i < mats.Length; i++) mats[i] = black;
                r.sharedMaterials = mats;
                if (!any) bounds = r.bounds;
                else bounds.Encapsulate(r.bounds);
                any = true;
            }
            if (!any)
            {
                Object.DestroyImmediate(go);
                return;
            }

            var camGo = new GameObject("SilhouetteCamera");
            Camera cam = camGo.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = Color.white;
            float aspect = SilhouetteWidth / (float)SilhouetteHeight;
            Vector3 size = bounds.size;
            if (topDown)
            {
                // Looking down with +Z (the head) toward the right of the image.
                cam.transform.SetPositionAndRotation(bounds.center + Vector3.up * (size.y + 10f), Quaternion.LookRotation(Vector3.down, Vector3.left));
                cam.orthographicSize = Mathf.Max(size.x * 0.5f, size.z * 0.5f / aspect) * 1.1f;
            }
            else
            {
                // From the +X side, so +Z (the head) is on the right.
                cam.transform.SetPositionAndRotation(bounds.center + Vector3.right * (size.x + 10f), Quaternion.LookRotation(Vector3.left, Vector3.up));
                cam.orthographicSize = Mathf.Max(size.y * 0.5f, size.z * 0.5f / aspect) * 1.1f;
            }
            cam.nearClipPlane = 0.01f;
            cam.farClipPlane = 100f;

            Color[] pixels = Render(cam, SilhouetteWidth * 2, SilhouetteHeight * 2);
            Object.DestroyImmediate(camGo);
            Object.DestroyImmediate(go);

            Color[] small = Downsample(pixels, SilhouetteWidth * 2, SilhouetteHeight * 2, 2);
            for (int i = 0; i < small.Length; i++)
            {
                float alpha = 1f - small[i].grayscale;
                small[i] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha * 1.05f));
            }
            SavePng(SpeciesFolder + "/" + fileName + ".png", small, SilhouetteWidth, SilhouetteHeight, alpha: true);
        }

        // ---------- Pixels ----------

        private static Color[] Render(Camera cam, int width, int height)
        {
            var rt = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { antiAliasing = 4 };
            RenderTexture previous = RenderTexture.active;
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var read = new Texture2D(width, height, TextureFormat.RGBA32, false);
            read.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            read.Apply();
            RenderTexture.active = previous;
            cam.targetTexture = null;
            Color[] pixels = read.GetPixels();
            Object.DestroyImmediate(read);
            rt.Release();
            Object.DestroyImmediate(rt);
            return pixels;
        }

        private static Color[] Downsample(Color[] source, int width, int height, int factor)
        {
            int w = width / factor, h = height / factor;
            var result = new Color[w * h];
            float inv = 1f / (factor * factor);
            for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color sum = Color.clear;
                for (int dy = 0; dy < factor; dy++)
                for (int dx = 0; dx < factor; dx++)
                    sum += source[(y * factor + dy) * width + x * factor + dx];
                result[y * w + x] = sum * inv;
            }
            return result;
        }

        private static Color[] BoxBlur(Color[] source, int width, int height, int radius)
        {
            var temp = new Color[source.Length];
            var result = new Color[source.Length];
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                Color sum = Color.clear;
                int count = 0;
                for (int k = -radius; k <= radius; k++)
                {
                    int sx = Mathf.Clamp(x + k, 0, width - 1);
                    sum += source[y * width + sx];
                    count++;
                }
                temp[y * width + x] = sum / count;
            }
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                Color sum = Color.clear;
                int count = 0;
                for (int k = -radius; k <= radius; k++)
                {
                    int sy = Mathf.Clamp(y + k, 0, height - 1);
                    sum += temp[sy * width + x];
                    count++;
                }
                result[y * width + x] = sum / count;
            }
            return result;
        }

        private static Texture2D SavePng(string path, Color[] pixels, int width, int height, bool alpha)
        {
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.SetPixels(pixels);
            tex.Apply();
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.textureType = TextureImporterType.Default;
            importer.mipmapEnabled = false;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.alphaIsTransparency = alpha;
            importer.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }
    }
}
