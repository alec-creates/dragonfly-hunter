using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Puts the style B creature models (Blender exports in Assets/Models/Creatures) on the game's bugs: imports the
    /// FBX files as readable meshes with no materials, fills Resources/CreatureMeshes with their pieces, turns the
    /// wing materials into the iridescent wing shader in palette colours, and adds a <see cref="CreatureMeshSkin"/> to
    /// the Model of the dragonfly and mantis prefabs and of the bodies already placed in MarshRun and FlightTest. The
    /// scene builders add the skin themselves, so rebuilding a scene keeps it. Safe to run again.
    /// </summary>
    public static class StyleBCreatureBuilder
    {
        private const string DragonflyModelPath = "Assets/Models/Creatures/DragonflyStyleB.fbx";
        private const string MantisModelPath = "Assets/Models/Creatures/MantisStyleB.fbx";
        // Optional: the walking legs and abdomens of the same models, cut at their joints (CreatureJoints).
        private const string DragonflySplitPath = "Assets/Models/Creatures/DragonflyStyleBSplit.fbx";
        private const string MantisSplitPath = "Assets/Models/Creatures/MantisStyleBSplit.fbx";
        private const string MeshSetPath = "Assets/Resources/CreatureMeshes.asset";
        private const string WingShaderName = "DragonflyHunter/IridescentWing";

        private static readonly (string path, CreatureKind kind)[] Prefabs =
        {
            (SceneBuildUtils.PrefabFolder + "/NetworkDragonfly.prefab", CreatureKind.Dragonfly),
            (SceneBuildUtils.PrefabFolder + "/NpcDragonfly.prefab", CreatureKind.Dragonfly),
            (SceneBuildUtils.PrefabFolder + "/NpcMantis.prefab", CreatureKind.Mantis),
        };

        private static readonly string[] Scenes = { "Assets/Scenes/MarshRun.unity", "Assets/Scenes/FlightTest.unity" };

        [MenuItem("Dragonfly Hunter/Apply Style B Creatures")]
        public static void Build()
        {
            ConfigureImport(DragonflyModelPath);
            ConfigureImport(MantisModelPath);
            ConfigureImport(DragonflySplitPath);
            ConfigureImport(MantisSplitPath);
            BuildMeshSet();
            StyleWings();
            foreach ((string path, CreatureKind kind) in Prefabs) SkinPrefab(path, kind);
            foreach (string scene in Scenes) SkinScene(scene);
            AssetDatabase.SaveAssets();
            Debug.Log("Dragonfly Hunter: style B creature models applied.");
        }

        /// <summary>
        /// Rebuilds only Resources/CreatureMeshes from the models and their split pieces (after a Blender re-export), leaving
        /// every prefab, scene and material alone. Batch: -executeMethod DragonflyHunter.EditorTools.StyleBCreatureBuilder.BuildMeshSetOnly
        /// </summary>
        public static void BuildMeshSetOnly()
        {
            // A file only just copied in may not be known yet.
            AssetDatabase.Refresh();
            ConfigureImport(MantisModelPath);
            ConfigureImport(DragonflySplitPath);
            ConfigureImport(MantisSplitPath);
            BuildMeshSet();
            AssetDatabase.SaveAssets();
            Debug.Log("Dragonfly Hunter: creature mesh set rebuilt.");
        }

        private static void ConfigureImport(string path)
        {
            if (!(AssetImporter.GetAtPath(path) is ModelImporter importer)) return;
            importer.isReadable = true; // model-space pieces are fitted to their transform at run time
            importer.materialImportMode = ModelImporterMaterialImportMode.None;
            importer.importAnimation = false;
            importer.animationType = ModelImporterAnimationType.None;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importNormals = ModelImporterNormals.Import;
            importer.weldVertices = false;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.SaveAndReimport();
        }

        private static void BuildMeshSet()
        {
            Dictionary<string, Mesh> dragonfly = Meshes(DragonflyModelPath);
            Dictionary<string, Mesh> mantis = Meshes(MantisModelPath);
            var set = AssetDatabase.LoadAssetAtPath<CreatureMeshSet>(MeshSetPath);
            if (set == null)
            {
                set = ScriptableObject.CreateInstance<CreatureMeshSet>();
                AssetDatabase.CreateAsset(set, MeshSetPath);
            }
            set.Set(new[]
            {
                Part("Thorax", dragonfly, "Thorax"),
                Part("Head", dragonfly, "Head"),
                Part("Abdomen", dragonfly, "Abdomen", piece: "Abdomen"),
                Part("WingPivotL/Wing", dragonfly, "WingL"),
                Part("WingPivotR/Wing", dragonfly, "WingR"),
                Part("Legs", dragonfly, "Legs", modelSpace: true, add: true, materialFrom: "Head"),
            }, new[]
            {
                Part("Thorax", mantis, "Thorax"),
                Part("Head", mantis, "Head"),
                Part("Abdomen", mantis, "Abdomen", piece: "Abdomen"),
                Part("WingPivotL/Wing|WingPivotL/WingL", mantis, "WingL"),
                Part("WingPivotR/Wing|WingPivotR/WingR", mantis, "WingR"),
                Part("Antenna|AntennaL|AntennaR", mantis, "Antenna"),
                Part("ForelegL|ForelegR", mantis, "Foreleg", piece: "Foreleg"),
                Part("", mantis, "Forearm", piece: "Forearm"),
                Part("", mantis, "Coxa", piece: "Coxa"),
                Part("", mantis, "Eye", piece: "Eye"),
                Part("LegMidL", mantis, "LegMidL", modelSpace: true),
                Part("LegMidR", mantis, "LegMidR", modelSpace: true),
                Part("LegHindL", mantis, "LegHindL", modelSpace: true),
                Part("LegHindR", mantis, "LegHindR", modelSpace: true),
            }, SplitParts(DragonflySplitPath, CreatureKind.Dragonfly), SplitParts(MantisSplitPath, CreatureKind.Mantis));
            CheckSplit(set, DragonflySplitPath, CreatureKind.Dragonfly);
            CheckSplit(set, MantisSplitPath, CreatureKind.Mantis);
            EditorUtility.SetDirty(set);
        }

        private static void CheckSplit(CreatureMeshSet set, string path, CreatureKind kind)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) return;
            string problem = set.SplitProblem(kind);
            if (problem != null) Debug.LogError("Dragonfly Hunter: " + path + ": " + problem);
        }

        /// <summary>The pieces cut at the joints, or none without the file: the creature then keeps its whole legs and abdomen.</summary>
        private static CreatureMeshSet.Part[] SplitParts(string path, CreatureKind kind)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) return new CreatureMeshSet.Part[0];
            Dictionary<string, Mesh> meshes = Meshes(path);
            var parts = new List<CreatureMeshSet.Part>();
            for (int i = 0; i < CreatureJoints.LegCount; i++)
            {
                string upper = CreatureJoints.LegName(i) + CreatureJoints.UpperSuffix;
                string lower = CreatureJoints.LegName(i) + CreatureJoints.LowerSuffix;
                parts.Add(Part(upper, meshes, upper, modelSpace: true));
                parts.Add(Part(lower, meshes, lower, modelSpace: true));
            }
            for (int i = 1; i <= CreatureJoints.Abdomen(kind).Count + 1; i++)
                parts.Add(Part(CreatureJoints.AbdomenPrefix + i, meshes, CreatureJoints.AbdomenPrefix + i));
            return parts.ToArray();
        }

        private static Dictionary<string, Mesh> Meshes(string path)
        {
            var found = new Dictionary<string, Mesh>();
            foreach (Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                if (asset is Mesh mesh) found[mesh.name] = mesh;
            if (found.Count == 0) Debug.LogWarning("Dragonfly Hunter: no meshes in " + path);
            return found;
        }

        private static CreatureMeshSet.Part Part(string path, Dictionary<string, Mesh> meshes, string mesh, bool modelSpace = false,
                                                 bool add = false, string materialFrom = "", string piece = "")
        {
            if (!meshes.TryGetValue(mesh, out Mesh found)) Debug.LogWarning("Dragonfly Hunter: missing creature mesh " + mesh);
            return new CreatureMeshSet.Part
            {
                path = path, mesh = found, modelSpace = modelSpace, addIfMissing = add, materialFrom = materialFrom, partPiece = piece,
            };
        }

        /// <summary>The dragonfly's wings see-through with an iridescent sheen; the mantis's leathery and nearly opaque.</summary>
        private static void StyleWings()
        {
            MarshPalette palette = MarshPalette.Load();
            Shader shader = Shader.Find(WingShaderName);
            if (shader == null) return;
            Wing("DragonflyWing", shader, palette.dragonflyWing, palette.wingIridescence, 0.9f, palette.wingVein, true);
            Wing("NpcDragonflyWing", shader, palette.dragonflyWing, palette.wingIridescence, 0.9f, palette.wingVein, true);
            Color mantis = palette.mantisWing;
            mantis.a = 0.88f;
            Wing("MantisWing", shader, mantis, palette.mantisWing, 0.25f, palette.wingVein, false);
        }

        // Clear wings: veins, a dark outline and little diffuse light. Leathery wings (the mantis's): none of that.
        private static void Wing(string name, Shader shader, Color color, Color sheen, float sheenStrength, Color vein, bool clear)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(SceneBuildUtils.MaterialFolder + "/" + name + ".mat");
            if (material == null) return;
            material.shader = shader;
            material.SetColor("_BaseColor", color);
            material.SetColor("_SheenColor", sheen);
            material.SetFloat("_SheenStrength", sheenStrength);
            material.SetColor("_VeinColor", vein);
            material.SetFloat("_Veins", clear ? 1f : 0f);
            material.SetFloat("_Edges", clear ? 1f : 0f);
            material.SetFloat("_Diffuse", clear ? 0.25f : 1f);
            material.renderQueue = -1;
            EditorUtility.SetDirty(material);
        }

        private static void SkinPrefab(string path, CreatureKind kind)
        {
            if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) return;
            GameObject root = PrefabUtility.LoadPrefabContents(path);
            Transform model = root.transform.Find("Model");
            if (model != null && Ensure(model, kind)) PrefabUtility.SaveAsPrefabAsset(root, path);
            PrefabUtility.UnloadPrefabContents(root);
        }

        private static void SkinScene(string path)
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(path) == null) return;
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
            bool changed = false;
            foreach (GameObject top in scene.GetRootGameObjects())
            {
                foreach (Transform t in top.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name != "Model" || t.Find("Thorax") == null) continue;
                    CreatureKind kind = KindOf(t);
                    if (kind != CreatureKind.None) changed |= Ensure(t, kind);
                }
            }
            if (changed) EditorSceneManager.SaveScene(scene);
        }

        // A body is a dragonfly or a mantis by its controller (player or NPC), read off the components above its model.
        private static CreatureKind KindOf(Transform model)
        {
            foreach (MonoBehaviour behaviour in model.GetComponentsInParent<MonoBehaviour>(true))
            {
                if (behaviour == null) continue;
                string type = behaviour.GetType().Name;
                if (type.StartsWith("Mantis")) return CreatureKind.Mantis;
                if (type.StartsWith("Dragonfly")) return CreatureKind.Dragonfly;
            }
            return CreatureKind.None;
        }

        private static bool Ensure(Transform model, CreatureKind kind)
        {
            if (model.TryGetComponent(out CreatureMeshSkin skin))
            {
                if (skin.Kind == kind) return false;
                skin.Configure(kind);
                EditorUtility.SetDirty(skin);
                return true;
            }
            model.gameObject.AddComponent<CreatureMeshSkin>().Configure(kind);
            return true;
        }
    }
}
