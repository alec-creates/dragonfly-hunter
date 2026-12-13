using System.Collections.Generic;
using System.IO;
using DragonflyHunter.Core;
using DragonflyHunter.Nymph;
using DragonflyHunter.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Builds the greybox NymphTest scene from code, so the prototype works from a fresh clone
    /// without hand-wiring anything. Menu: Dragonfly Hunter > Build Nymph Test Scene.
    /// Safe to run again: it overwrites the scene, prefab and materials it made before.
    /// </summary>
    public static class NymphTestSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/NymphTest.unity";
        private const string PrefabFolder = "Assets/Prefabs";
        private const string MaterialFolder = "Assets/Art/Materials";
        private const float PondHalfSize = 15f;

        [MenuItem("Dragonfly Hunter/Build Nymph Test Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolder("Assets/Scenes");
            EnsureFolder(PrefabFolder);
            EnsureFolder(MaterialFolder);

            Material water = MakeMaterial("PondFloor", new Color(0.16f, 0.32f, 0.30f));
            Material wall = MakeMaterial("PondEdge", new Color(0.30f, 0.26f, 0.18f));
            Material nymphMat = MakeMaterial("Nymph", new Color(0.45f, 0.38f, 0.20f));
            Material jawMat = MakeMaterial("NymphJaw", new Color(0.85f, 0.55f, 0.25f));
            Material preyMat = MakeMaterial("Tadpole", new Color(0.12f, 0.12f, 0.12f));
            Material fishMat = MakeMaterial("Fish", new Color(0.75f, 0.45f, 0.20f));
            Material reedMat = MakeMaterial("Reeds", new Color(0.35f, 0.60f, 0.25f));

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Light
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.transform.rotation = Quaternion.Euler(55f, -30f, 0f);

            // Pond floor and edges
            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "PondFloor";
            floor.transform.localScale = new Vector3(PondHalfSize * 0.2f, 1f, PondHalfSize * 0.2f);
            floor.GetComponent<Renderer>().sharedMaterial = water;

            var edges = new GameObject("PondEdges").transform;
            MakeWall(edges, wall, new Vector3(0, 1, PondHalfSize), new Vector3(PondHalfSize * 2 + 1, 2, 1));
            MakeWall(edges, wall, new Vector3(0, 1, -PondHalfSize), new Vector3(PondHalfSize * 2 + 1, 2, 1));
            MakeWall(edges, wall, new Vector3(PondHalfSize, 1, 0), new Vector3(1, 2, PondHalfSize * 2 + 1));
            MakeWall(edges, wall, new Vector3(-PondHalfSize, 1, 0), new Vector3(1, 2, PondHalfSize * 2 + 1));

            // Game state and HUD
            var systems = new GameObject("RunSystems");
            systems.AddComponent<RunState>();
            systems.AddComponent<NymphHUD>();

            // Player
            GameObject nymph = BuildNymph(nymphMat, jawMat);

            // Camera
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.10f, 0.20f, 0.22f);
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = nymph.transform.position + new Vector3(0, 14, -8);
            camGo.transform.LookAt(nymph.transform);
            var topDown = camGo.AddComponent<TopDownCamera>();
            topDown.SetTarget(nymph.transform);
            SceneBuildUtils.AttachThreatFeedback(systems, cam, topDown, null);

            // Cover: a few reed beds
            var reeds = new GameObject("ReedBeds").transform;
            MakeReedBed(reeds, reedMat, new Vector3(-8, 0, 7), 3f);
            MakeReedBed(reeds, reedMat, new Vector3(9, 0, -6), 2.5f);
            MakeReedBed(reeds, reedMat, new Vector3(-6, 0, -9), 2.5f);
            MakeReedBed(reeds, reedMat, new Vector3(7, 0, 9), 2f);

            // Prey
            Prey tadpolePrefab = BuildTadpolePrefab(preyMat);
            var spawnerGo = new GameObject("PreySpawner");
            var spawner = spawnerGo.AddComponent<PreySpawner>();
            SetRef(spawner, "preyPrefab", tadpolePrefab);

            // One of each rare gene carrier, on top of the common tadpoles.
            RarePreyPrefabBuilder.AddNymphRareSpawners();

            // Predator with a square patrol route
            BuildFish(fishMat);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();

            Debug.Log("Dragonfly Hunter: built " + ScenePath + ". Press Play. WASD/stick to swim, Shift/B to dash, Space/click/A to strike.");
        }

        private static GameObject BuildNymph(Material bodyMat, Material jawMat)
        {
            var root = new GameObject("Nymph");
            root.transform.position = new Vector3(0, 0.5f, 0);

            var col = root.AddComponent<CapsuleCollider>();
            col.direction = 2; // along Z, the nymph lies flat
            col.radius = 0.35f;
            col.height = 1.4f;

            root.AddComponent<Rigidbody>();
            root.AddComponent<NymphController>();
            var strike = root.AddComponent<NymphStrike>();

            GameObject body = Visual(PrimitiveType.Capsule, root.transform, bodyMat);
            body.name = "Body";
            body.transform.localRotation = Quaternion.Euler(90, 0, 0);
            body.transform.localScale = new Vector3(0.7f, 0.7f, 0.5f);

            // Jaw pivot sits at the head; the cube is offset so it grows forward when scaled on Z.
            var jawPivot = new GameObject("JawPivot").transform;
            jawPivot.SetParent(root.transform, false);
            jawPivot.localPosition = new Vector3(0, 0, 0.65f);
            GameObject jaw = Visual(PrimitiveType.Cube, jawPivot, jawMat);
            jaw.name = "Jaw";
            jaw.transform.localPosition = new Vector3(0, 0, 0.5f);
            jaw.transform.localScale = new Vector3(0.25f, 0.12f, 1f);
            jawPivot.localScale = new Vector3(1f, 1f, 0.2f);

            SetRef(strike, "jawVisual", jawPivot);
            return root;
        }

        private static Prey BuildTadpolePrefab(Material mat)
        {
            var root = new GameObject("Tadpole");
            var col = root.AddComponent<SphereCollider>();
            col.radius = 0.25f;
            root.AddComponent<Rigidbody>();
            var prey = root.AddComponent<Prey>();

            GameObject head = Visual(PrimitiveType.Sphere, root.transform, mat);
            head.transform.localScale = Vector3.one * 0.45f;
            GameObject tail = Visual(PrimitiveType.Cube, root.transform, mat);
            tail.transform.localPosition = new Vector3(0, 0, -0.35f);
            tail.transform.localScale = new Vector3(0.06f, 0.15f, 0.45f);

            string path = PrefabFolder + "/Tadpole.prefab";
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
            Object.DestroyImmediate(root);
            return saved.GetComponent<Prey>();
        }

        private static void BuildFish(Material mat)
        {
            var root = new GameObject("Fish");
            root.transform.position = new Vector3(10, 0.6f, 10);

            var col = root.AddComponent<CapsuleCollider>();
            col.direction = 2;
            col.radius = 0.5f;
            col.height = 2.2f;
            root.AddComponent<Rigidbody>();
            var fish = root.AddComponent<FishPredator>();

            GameObject body = Visual(PrimitiveType.Capsule, root.transform, mat);
            body.transform.localRotation = Quaternion.Euler(90, 0, 0);
            body.transform.localScale = new Vector3(1f, 1.1f, 0.6f);

            var route = new GameObject("FishPatrolRoute").transform;
            var points = new List<Transform>();
            Vector3[] corners = { new(10, 0.6f, 10), new(10, 0.6f, -10), new(-10, 0.6f, -10), new(-10, 0.6f, 10) };
            for (int i = 0; i < corners.Length; i++)
            {
                var p = new GameObject("Point" + i).transform;
                p.SetParent(route, false);
                p.position = corners[i];
                points.Add(p);
            }

            var so = new SerializedObject(fish);
            SerializedProperty arr = so.FindProperty("patrolPoints");
            arr.arraySize = points.Count;
            for (int i = 0; i < points.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = points[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void MakeReedBed(Transform parent, Material mat, Vector3 centre, float radius)
        {
            var bed = new GameObject("ReedBed");
            bed.transform.SetParent(parent, false);
            bed.transform.position = centre + Vector3.up * 0.5f;

            var trigger = bed.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.size = new Vector3(radius * 2f, 2f, radius * 2f);
            bed.AddComponent<HidingCover>();

            // Deterministic placement so the scene looks the same every rebuild.
            var rng = new System.Random(centre.GetHashCode());
            for (int i = 0; i < 14; i++)
            {
                GameObject stalk = Visual(PrimitiveType.Cylinder, bed.transform, mat);
                float x = (float)(rng.NextDouble() * 2 - 1) * radius * 0.9f;
                float z = (float)(rng.NextDouble() * 2 - 1) * radius * 0.9f;
                float h = 1.5f + (float)rng.NextDouble() * 1.5f;
                stalk.transform.localPosition = new Vector3(x, h - 0.5f, z);
                stalk.transform.localScale = new Vector3(0.12f, h, 0.12f);
            }
        }

        private static void MakeWall(Transform parent, Material mat, Vector3 position, Vector3 size)
        {
            GameObject w = GameObject.CreatePrimitive(PrimitiveType.Cube);
            w.name = "Edge";
            w.transform.SetParent(parent, false);
            w.transform.position = position;
            w.transform.localScale = size;
            w.GetComponent<Renderer>().sharedMaterial = mat;
        }

        /// <summary>A primitive used only for looks: its collider is removed.</summary>
        private static GameObject Visual(PrimitiveType type, Transform parent, Material mat)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.GetComponent<Renderer>().sharedMaterial = mat;
            return go;
        }

        private static Material MakeMaterial(string name, Color color)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");

            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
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

        private static void SetRef(Object target, string field, Object value)
        {
            var so = new SerializedObject(target);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static void AddSceneToBuildSettings(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Exists(s => s.path == path)) return;
            scenes.Add(new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
