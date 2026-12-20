using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Writes the textures, meshes and sounds the marsh builder generates from code into the project, so the scene
    /// needs no hand-made art: PNGs and WAVs on disk (imported with the right settings), meshes as assets.
    /// </summary>
    internal static class ProceduralAssets
    {
        public const string TextureFolder = "Assets/Art/Textures/Generated";
        public const string MeshFolder = "Assets/Art/Meshes/Generated";
        public const string AudioFolder = "Assets/Audio/Marsh";

        public enum TextureKind { Color, Linear, NormalFromHeight }

        /// <summary>Paints a texture pixel by pixel (u, v in 0..1), saves it as a PNG and imports it.</summary>
        public static Texture2D SaveTexture(string name, int width, int height, Func<float, float, Color> paint,
                                            TextureKind kind = TextureKind.Color, bool repeat = false, bool alpha = false)
        {
            SceneBuildUtils.EnsureFolder(TextureFolder);
            var tex = new Texture2D(width, height, TextureFormat.RGBA32, false, kind != TextureKind.Color);
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                float v = (y + 0.5f) / height;
                for (int x = 0; x < width; x++) pixels[y * width + x] = paint((x + 0.5f) / width, v);
            }
            tex.SetPixels32(pixels);
            tex.Apply();
            string path = $"{TextureFolder}/{name}.png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);

            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            importer.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.alphaIsTransparency = alpha;
            importer.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            importer.sRGBTexture = kind == TextureKind.Color;
            if (kind == TextureKind.NormalFromHeight)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.convertToNormalmap = true;
                importer.heightmapScale = 0.12f;
            }
            else
            {
                importer.textureType = TextureImporterType.Default;
            }
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Saves a generated mesh as an asset, replacing the last one of that name.</summary>
        public static Mesh SaveMesh(Mesh mesh, string name)
        {
            SceneBuildUtils.EnsureFolder(MeshFolder);
            string path = $"{MeshFolder}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        /// <summary>
        /// Saves a generated mesh as an asset, overwriting the one of that name in place when it exists, so scenes and
        /// prefabs that already use it keep their reference (its GUID stays). Returns the saved asset.
        /// </summary>
        public static Mesh SaveMeshInPlace(Mesh mesh, string name)
        {
            SceneBuildUtils.EnsureFolder(MeshFolder);
            string path = $"{MeshFolder}/{name}.asset";
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            existing.Clear();
            EditorUtility.CopySerialized(mesh, existing);
            existing.name = name;
            UnityEngine.Object.DestroyImmediate(mesh);
            EditorUtility.SetDirty(existing);
            return existing;
        }

        /// <summary>
        /// Writes a mono 16-bit WAV, unless one is already there: a sound someone has replaced by hand is kept.
        /// Returns the imported clip.
        /// </summary>
        public static AudioClip SaveWavIfMissing(string name, int sampleRate, Func<int, float[]> synthesize)
        {
            SceneBuildUtils.EnsureFolder(AudioFolder);
            string path = $"{AudioFolder}/{name}.wav";
            if (!File.Exists(path))
            {
                WriteWav(path, synthesize(sampleRate), sampleRate);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
                var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                AudioImporterSampleSettings settings = importer.defaultSampleSettings;
                settings.loadType = AudioClipLoadType.CompressedInMemory;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = 0.6f;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        private static void WriteWav(string path, float[] samples, int sampleRate)
        {
            using var stream = new FileStream(path, FileMode.Create);
            using var writer = new BinaryWriter(stream);
            int dataBytes = samples.Length * 2;
            writer.Write(new[] { 'R', 'I', 'F', 'F' });
            writer.Write(36 + dataBytes);
            writer.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
            writer.Write(16);
            writer.Write((short)1); // PCM
            writer.Write((short)1); // mono
            writer.Write(sampleRate);
            writer.Write(sampleRate * 2);
            writer.Write((short)2);
            writer.Write((short)16);
            writer.Write(new[] { 'd', 'a', 't', 'a' });
            writer.Write(dataBytes);
            for (int i = 0; i < samples.Length; i++)
                writer.Write((short)Mathf.RoundToInt(Mathf.Clamp(samples[i], -1f, 1f) * 32767f));
        }

        // ---- Noise --------------------------------------------------------------------------------------------

        /// <summary>Smooth value noise in about 0..1, deterministic for a seed.</summary>
        public static float ValueNoise(float x, float y, int seed)
        {
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float xf = x - xi, yf = y - yi;
            float u = xf * xf * (3f - 2f * xf), v = yf * yf * (3f - 2f * yf);
            float a = Hash(xi, yi, seed), b = Hash(xi + 1, yi, seed), c = Hash(xi, yi + 1, seed), d = Hash(xi + 1, yi + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, u), Mathf.Lerp(c, d, u), v);
        }

        /// <summary>Layered value noise in about 0..1.</summary>
        public static float Fbm(float x, float y, int seed, int octaves = 4)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            for (int i = 0; i < octaves; i++)
            {
                sum += ValueNoise(x, y, seed + i * 101) * amp;
                norm += amp;
                x *= 2.03f;
                y *= 2.03f;
                amp *= 0.5f;
            }
            return sum / norm;
        }

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 144269504);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / 16777215f;
            }
        }
    }
}
