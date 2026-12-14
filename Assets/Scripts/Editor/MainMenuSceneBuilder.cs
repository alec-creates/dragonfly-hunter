using System.Collections.Generic;
using System.IO;
using DragonflyHunter.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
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

        /// <summary>The marsh at reed height, looking north across the ponds, softened and darkened.</summary>
        private static Texture2D RenderBackdrop()
        {
            EditorSceneManager.OpenScene(MarshScenePath, OpenSceneMode.Single);
            var camGo = new GameObject("BackdropCamera");
            Camera cam = camGo.AddComponent<Camera>();
            cam.transform.position = new Vector3(0f, 6f, -30f);
            cam.transform.rotation = Quaternion.Euler(6f, 15f, 0f);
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

        /// <summary>One soft-edged shape of a silhouette: an ellipse (or a capsule) and how opaque it is.</summary>
        private readonly struct Shape
        {
            public readonly bool Capsule;
            public readonly Vector2 A;
            public readonly Vector2 B;
            public readonly float Radius;
            public readonly float Angle;
            public readonly float Alpha;

            private Shape(bool capsule, Vector2 a, Vector2 b, float radius, float angle, float alpha)
            {
                Capsule = capsule;
                A = a;
                B = b;
                Radius = radius;
                Angle = angle;
                Alpha = alpha;
            }

            /// <summary>An ellipse centred at (x, y) with half-axes rx, ry, turned by degrees.</summary>
            public static Shape Ellipse(float x, float y, float rx, float ry, float degrees = 0f, float alpha = 1f) =>
                new Shape(false, new Vector2(x, y), new Vector2(rx, ry), 0f, degrees, alpha);

            /// <summary>A rounded line from (x1, y1) to (x2, y2).</summary>
            public static Shape Line(float x1, float y1, float x2, float y2, float radius, float alpha = 1f) =>
                new Shape(true, new Vector2(x1, y1), new Vector2(x2, y2), radius, 0f, alpha);

            /// <summary>A wing: an ellipse from a root point, pointing at an angle, with a length and half-width.</summary>
            public static Shape Wing(float rootX, float rootY, float degrees, float length, float halfWidth, float alpha)
            {
                float r = degrees * Mathf.Deg2Rad;
                var centre = new Vector2(rootX, rootY) + new Vector2(Mathf.Cos(r), Mathf.Sin(r)) * (length * 0.5f);
                return Ellipse(centre.x, centre.y, length * 0.5f, halfWidth, degrees, alpha);
            }

            /// <summary>Signed distance in pixels (negative inside), approximate for ellipses.</summary>
            public float Distance(Vector2 p)
            {
                if (Capsule)
                {
                    Vector2 ab = B - A;
                    float t = Mathf.Clamp01(Vector2.Dot(p - A, ab) / Mathf.Max(ab.sqrMagnitude, 0.0001f));
                    return Vector2.Distance(p, A + ab * t) - Radius;
                }
                float c = Mathf.Cos(-Angle * Mathf.Deg2Rad), s = Mathf.Sin(-Angle * Mathf.Deg2Rad);
                Vector2 d = p - A;
                var local = new Vector2(d.x * c - d.y * s, d.x * s + d.y * c);
                float k = new Vector2(local.x / B.x, local.y / B.y).magnitude;
                return (k - 1f) * Mathf.Min(B.x, B.y);
            }
        }

        /// <summary>
        /// Clean drawn silhouettes for the Species Select cards (the marsh bodies are still greybox): the dragonfly
        /// and moth from above, the mantis from the side, heads to the right. Wings are part see-through.
        /// </summary>
        private static void RenderSilhouettes()
        {
            var dragonfly = new[]
            {
                Shape.Wing(326f, 128f, 78f, 104f, 13f, 0.55f), Shape.Wing(326f, 128f, -78f, 104f, 13f, 0.55f),
                Shape.Wing(306f, 128f, 100f, 98f, 16f, 0.55f), Shape.Wing(306f, 128f, -100f, 98f, 16f, 0.55f),
                Shape.Line(300f, 128f, 128f, 128f, 5.5f), Shape.Line(150f, 128f, 118f, 128f, 4f),
                Shape.Ellipse(322f, 128f, 26f, 12f), Shape.Ellipse(357f, 128f, 12f, 15f),
            };
            var moth = new[]
            {
                Shape.Wing(286f, 128f, 112f, 150f, 40f, 0.9f), Shape.Wing(286f, 128f, -112f, 150f, 40f, 0.9f),
                Shape.Wing(262f, 128f, 148f, 100f, 36f, 0.75f), Shape.Wing(262f, 128f, -148f, 100f, 36f, 0.75f),
                Shape.Line(222f, 128f, 300f, 128f, 13f), Shape.Ellipse(312f, 128f, 12f, 12f),
                Shape.Line(318f, 122f, 352f, 92f, 2.5f), Shape.Line(318f, 134f, 352f, 164f, 2.5f),
                Shape.Ellipse(352f, 92f, 5f, 9f, 40f), Shape.Ellipse(352f, 164f, 5f, 9f, -40f),
            };
            // Side view; y grows upward in the image, so the legs point to small y.
            var mantis = new[]
            {
                Shape.Ellipse(186f, 112f, 86f, 17f, 6f), Shape.Ellipse(190f, 124f, 78f, 11f, 6f, 0.55f),
                Shape.Line(262f, 120f, 334f, 152f, 7f), Shape.Ellipse(350f, 160f, 14f, 10f, -15f),
                Shape.Line(356f, 168f, 398f, 196f, 1.6f), Shape.Line(352f, 168f, 384f, 206f, 1.6f),
                Shape.Line(326f, 148f, 346f, 108f, 6.5f), Shape.Line(346f, 108f, 372f, 140f, 5f), Shape.Line(372f, 140f, 380f, 126f, 3f),
                Shape.Line(266f, 116f, 250f, 66f, 3f), Shape.Line(250f, 66f, 266f, 30f, 2.5f),
                Shape.Line(250f, 112f, 226f, 64f, 3f), Shape.Line(226f, 64f, 216f, 28f, 2.5f),
                Shape.Line(214f, 104f, 168f, 64f, 3f), Shape.Line(168f, 64f, 132f, 28f, 2.5f),
                Shape.Line(200f, 102f, 160f, 70f, 3f), Shape.Line(160f, 70f, 118f, 34f, 2.5f),
            };
            SaveSilhouette("Dragonfly", dragonfly);
            SaveSilhouette("Moth", moth);
            SaveSilhouette("PrayingMantis", mantis);
        }

        private static void SaveSilhouette(string fileName, Shape[] shapes)
        {
            var pixels = new Color[SilhouetteWidth * SilhouetteHeight];
            for (int y = 0; y < SilhouetteHeight; y++)
            for (int x = 0; x < SilhouetteWidth; x++)
            {
                var p = new Vector2(x + 0.5f, y + 0.5f);
                float alpha = 0f;
                for (int i = 0; i < shapes.Length; i++)
                {
                    float coverage = Mathf.Clamp01(0.5f - shapes[i].Distance(p)) * shapes[i].Alpha;
                    alpha = Mathf.Max(alpha, coverage);
                }
                pixels[y * SilhouetteWidth + x] = new Color(1f, 1f, 1f, alpha);
            }
            SavePng(SpeciesFolder + "/" + fileName + ".png", pixels, SilhouetteWidth, SilhouetteHeight, alpha: true);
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
