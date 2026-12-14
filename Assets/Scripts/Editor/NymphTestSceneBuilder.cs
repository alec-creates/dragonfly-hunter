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
        private const float PondHalfSize = 24f;

        [MenuItem("Dragonfly Hunter/Build Nymph Test Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolder("Assets/Scenes");
            EnsureFolder(PrefabFolder);
            EnsureFolder(MaterialFolder);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // Light
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.1f;
            sun.transform.rotation = Quaternion.Euler(55f, -30f, 0f);

            // Game state and HUD
            var systems = new GameObject("RunSystems");
            systems.AddComponent<RunState>();
            systems.AddComponent<NymphHUD>();

            // Pond, creatures, and the player
            GameObject nymph = BuildPond(null, Vector3.zero, 1f, out _);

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

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();

            Debug.Log("Dragonfly Hunter: built " + ScenePath + ". Press Play. WASD/stick to swim, Shift/B to dash, Space/click/A to strike.");
        }

        /// <summary>Reed bed centres (relative to the pond centre) and radii. The live marsh grows emergence reeds above them.</summary>
        internal static readonly Vector3[] ReedBedOffsets = { new(-12, 0, 10.5f), new(13.5f, 0, -9), new(-9, 0, -13.5f), new(10.5f, 0, 13.5f) };
        internal static readonly float[] ReedBedRadii = { 3.5f, 3f, 3f, 2.5f };

        /// <summary>The pond's half width: the walls stand this far from the centre.</summary>
        internal const float PondHalf = PondHalfSize;
        /// <summary>The fish patrols a square this far out from the pond centre.</summary>
        private const float FishRoute = 16f;
        private const float NurseryRadius = 3f;
        /// <summary>Safe spawn patches: the middle and two far corners, clear of the fish's square and the reed beds.</summary>
        private static readonly Vector3[] NurseryOffsets = { new(0, 0, 0), new(-20, 0, -20), new(20, 0, 20) };

        /// <summary>
        /// Builds the nymph pond around <paramref name="centre"/> (the floor height): floor, edges, reed beds,
        /// tadpoles and rare prey, the fish and its patrol, and the nymph in the middle. Used by this scene and,
        /// sunk under the birth pond, by the live marsh. <paramref name="floorScale"/> widens only the floor, so
        /// a camera under a bigger scene never sees past it. Returns the nymph.
        /// </summary>
        internal static GameObject BuildPond(Transform parent, Vector3 centre, float floorScale, out Transform pondRoot)
        {
            EnsureFolder(PrefabFolder);
            EnsureFolder(MaterialFolder);
            Material water = MakeMaterial("PondFloor", new Color(0.16f, 0.32f, 0.30f));
            Material wall = MakeMaterial("PondEdge", new Color(0.30f, 0.26f, 0.18f));
            Material nymphMat = MakeMaterial("Nymph", new Color(0.45f, 0.38f, 0.20f));
            Material jawMat = MakeMaterial("NymphJaw", new Color(0.85f, 0.55f, 0.25f));
            Material preyMat = MakeMaterial("Tadpole", new Color(0.12f, 0.12f, 0.12f));
            Material fishMat = MakeMaterial("Fish", new Color(0.75f, 0.45f, 0.20f));
            Material reedMat = MakeMaterial("Reeds", new Color(0.35f, 0.60f, 0.25f));

            var root = new GameObject("NymphPond").transform;
            root.SetParent(parent, false);
            root.position = centre;
            pondRoot = root;

            GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Plane);
            floor.name = "PondFloor";
            floor.transform.SetParent(root, false);
            floor.transform.localScale = new Vector3(PondHalfSize * 0.2f * floorScale, 1f, PondHalfSize * 0.2f * floorScale);
            floor.GetComponent<Renderer>().sharedMaterial = water;

            var edges = new GameObject("PondEdges").transform;
            edges.SetParent(root, false);
            MakeWall(edges, wall, new Vector3(0, 1, PondHalfSize), new Vector3(PondHalfSize * 2 + 1, 2, 1));
            MakeWall(edges, wall, new Vector3(0, 1, -PondHalfSize), new Vector3(PondHalfSize * 2 + 1, 2, 1));
            MakeWall(edges, wall, new Vector3(PondHalfSize, 1, 0), new Vector3(1, 2, PondHalfSize * 2 + 1));
            MakeWall(edges, wall, new Vector3(-PondHalfSize, 1, 0), new Vector3(1, 2, PondHalfSize * 2 + 1));

            // Cover: a few reed beds
            var reeds = new GameObject("ReedBeds").transform;
            reeds.SetParent(root, false);
            for (int i = 0; i < ReedBedOffsets.Length; i++) MakeReedBed(reeds, reedMat, centre + ReedBedOffsets[i], ReedBedRadii[i]);

            // Prey, spawned around the pond centre
            Prey tadpolePrefab = BuildTadpolePrefab(preyMat);
            var spawner = new GameObject("PreySpawner").AddComponent<PreySpawner>();
            spawner.transform.SetParent(root, false);
            SetRef(spawner, "preyPrefab", tadpolePrefab);
            var spawnerSo = new SerializedObject(spawner);
            spawnerSo.FindProperty("spawnHalfSize").floatValue = PondHalfSize - 3f;
            spawnerSo.FindProperty("targetCount").intValue = 12;
            spawnerSo.ApplyModifiedPropertiesWithoutUndo();

            // Nurseries: shaded patches where a life starts, which the fish keeps out of.
            Material nurseryMat = MakeMaterial("Nursery", new Color(0.42f, 0.55f, 0.30f));
            var nurseryRoot = new GameObject("Nurseries").transform;
            nurseryRoot.SetParent(root, false);
            var nurseries = new NymphNursery[NurseryOffsets.Length];
            for (int i = 0; i < NurseryOffsets.Length; i++)
            {
                var n = new GameObject("Nursery" + i);
                n.transform.SetParent(nurseryRoot, false);
                n.transform.position = centre + NurseryOffsets[i];
                nurseries[i] = n.AddComponent<NymphNursery>();
                GameObject patch = SceneBuildUtils.Visual(PrimitiveType.Cylinder, n.transform, nurseryMat, "Patch");
                patch.transform.localPosition = new Vector3(0f, 0.03f, 0f);
                patch.transform.localScale = new Vector3(NurseryRadius * 2f, 0.02f, NurseryRadius * 2f);
            }

            // One of each rare gene carrier, on top of the common tadpoles.
            RarePreyPrefabBuilder.AddNymphRareSpawners(root);

            // Predator with a square patrol route
            BuildFish(fishMat, root, centre, nurseries);

            GameObject nymph = BuildNymph(nymphMat, jawMat);
            SetArrayRef(nymph.GetComponent<NymphController>(), "nurseries", nurseries);
            nymph.transform.SetParent(root, false);
            nymph.transform.position = centre + new Vector3(0, 0.5f, 0);
            return nymph;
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

        private static void SetArrayRef(Object target, string field, Object[] items)
        {
            var so = new SerializedObject(target);
            SerializedProperty list = so.FindProperty(field);
            list.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildFish(Material mat, Transform parent, Vector3 centre, NymphNursery[] nurseries)
        {
            var root = new GameObject("Fish");
            root.transform.SetParent(parent, false);
            root.transform.position = centre + new Vector3(FishRoute, 0.6f, FishRoute);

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
            route.SetParent(parent, false);
            var points = new List<Transform>();
            Vector3[] corners = { new(FishRoute, 0.6f, FishRoute), new(FishRoute, 0.6f, -FishRoute), new(-FishRoute, 0.6f, -FishRoute), new(-FishRoute, 0.6f, FishRoute) };
            for (int i = 0; i < corners.Length; i++)
            {
                var p = new GameObject("Point" + i).transform;
                p.SetParent(route, false);
                p.position = centre + corners[i];
                points.Add(p);
            }

            var so = new SerializedObject(fish);
            SerializedProperty arr = so.FindProperty("patrolPoints");
            arr.arraySize = points.Count;
            for (int i = 0; i < points.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = points[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            SetArrayRef(fish, "nurseries", nurseries);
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
            w.transform.localPosition = position;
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
