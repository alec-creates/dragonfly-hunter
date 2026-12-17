using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using Unity.Netcode;
using UnityEditor;
using UnityEngine;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Makes what the generated marsh needs at runtime: the generation numbers (Resources/MarshGenSettings, defaults the
    /// first time, tuning kept after), the terrarium glass material, the look (Resources/MarshLook: the marsh's existing
    /// ground, water, reed, log, rock and food materials plus the glass and the broad-leaf WindFoliage materials), and the MarshSeedSync network prefab, listed in
    /// DefaultNetworkPrefabs so the host can share its seed. No scene changes. Safe to run again.
    /// Menu: Dragonfly Hunter > Build Marsh Generation Assets. The Marsh Run scene builder runs it too.
    /// </summary>
    public static class MarshGenAssetsBuilder
    {
        private const string SettingsPath = "Assets/Resources/" + MarshGenSettings.ResourcePath + ".asset";
        private const string LookPath = "Assets/Resources/" + MarshLook.ResourcePath + ".asset";
        private const string GlassPath = SceneBuildUtils.MaterialFolder + "/TerrariumGlass.mat";
        private const string SyncPrefabPath = SceneBuildUtils.PrefabFolder + "/MarshSeedSync.prefab";
        private const string PrefabListPath = "Assets/DefaultNetworkPrefabs.asset";

        [MenuItem("Dragonfly Hunter/Build Marsh Generation Assets")]
        public static void Build()
        {
            SceneBuildUtils.EnsureFolder("Assets/Resources");
            if (AssetDatabase.LoadAssetAtPath<MarshGenSettings>(SettingsPath) == null)
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<MarshGenSettings>(), SettingsPath);

            Material glass = GlassMaterial();
            var look = AssetDatabase.LoadAssetAtPath<MarshLook>(LookPath);
            if (look == null)
            {
                look = ScriptableObject.CreateInstance<MarshLook>();
                AssetDatabase.CreateAsset(look, LookPath);
            }
            look.Set(Mat("MarshGround"), Mat("MarshWater"), Mat("MarshGoalWater"),
                new[] { Mat("ReedGreen"), Mat("ReedOlive"), Mat("ReedDeep"), Mat("ReedStraw") },
                Mat("LogBark"), Mat("Rock"), Mat("NectarPetal"), Mat("RareBloomPetal"), Mat("FlowerStem"),
                Mat("MeadowLeaf"), glass);
            Shader wind = MarshFoliageBuilder.WindShader();
            look.SetBroadLeaves(
                MarshFoliageBuilder.Foliage(wind, "SkunkCabbage", new Color(0.30f, 0.22f, 0.21f), new Color(0.38f, 0.60f, 0.22f), 0.05f,
                    new MarshFoliageBuilder.WindStorm(0.22f, 1.5f, 0.5f, 0.3f)),
                MarshFoliageBuilder.Foliage(wind, "Arrowhead", new Color(0.20f, 0.36f, 0.18f), new Color(0.44f, 0.64f, 0.27f), 0.06f,
                    new MarshFoliageBuilder.WindStorm(0.25f, 1.5f, 0.5f, 0.3f)),
                MarshFoliageBuilder.Foliage(wind, "FernFrond", new Color(0.18f, 0.36f, 0.16f), new Color(0.40f, 0.58f, 0.26f), 0.06f,
                    new MarshFoliageBuilder.WindStorm(0.3f, 1.2f, 0.5f, 0.35f)));
            MarshLook.MarkBroadLeaf(look.SkunkCabbage);
            MarshLook.MarkBroadLeaf(look.Arrowhead);
            MarshLook.MarkBroadLeaf(look.FernFrond);
            EditorUtility.SetDirty(look);

            GameObject sync = SyncPrefab();
            var list = AssetDatabase.LoadAssetAtPath<NetworkPrefabsList>(PrefabListPath);
            if (list == null)
            {
                list = ScriptableObject.CreateInstance<NetworkPrefabsList>();
                AssetDatabase.CreateAsset(list, PrefabListPath);
            }
            if (!list.Contains(sync))
            {
                list.Add(new NetworkPrefab { Prefab = sync });
                EditorUtility.SetDirty(list);
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"Dragonfly Hunter: marsh generation assets at {SettingsPath} and {LookPath}, seed sync prefab at {SyncPrefabPath}.");
        }

        private static Material Mat(string name)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(SceneBuildUtils.MaterialFolder + "/" + name + ".mat");
            if (material == null) Debug.LogWarning($"Dragonfly Hunter: no {name} material yet; build the Marsh Run scene first.");
            return material;
        }

        private static Material GlassMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(GlassPath);
            if (material != null) return material;
            Shader shader = Shader.Find("DragonflyHunter/TerrariumGlass");
            if (shader == null)
            {
                Debug.LogWarning("Dragonfly Hunter: the TerrariumGlass shader is missing, so the glass stays invisible.");
                return null;
            }
            SceneBuildUtils.EnsureFolder(SceneBuildUtils.MaterialFolder);
            material = new Material(shader) { name = "TerrariumGlass" };
            AssetDatabase.CreateAsset(material, GlassPath);
            return material;
        }

        private static GameObject SyncPrefab()
        {
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(SyncPrefabPath);
            if (existing != null && existing.TryGetComponent(out MarshSeedSync _)) return existing;
            SceneBuildUtils.EnsureFolder(SceneBuildUtils.PrefabFolder);
            var root = new GameObject("MarshSeedSync");
            root.AddComponent<NetworkObject>();
            root.AddComponent<MarshSeedSync>();
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, SyncPrefabPath);
            Object.DestroyImmediate(root);
            return saved;
        }
    }
}
