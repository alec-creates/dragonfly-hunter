using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static DragonflyHunter.EditorTools.SceneBuildUtils;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Builds the MarshRun scene for Milestone 3: the adult phase of a full generation.
    /// The dragonfly starts over its birth pond at the south end of a long marsh, has to keep
    /// eating flies, dodge diving birds, and reach the better pond at the north end to lay eggs.
    /// The scene also carries a NetworkManager and a Host / Join panel for local two-player tests:
    /// without a session the scene's own dragonfly plays as before.
    /// Menu: Dragonfly Hunter > Build Marsh Run Scene. Safe to run again.
    /// </summary>
    public static class MarshRunSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/MarshRun.unity";
        private const float HalfWidth = 40f;   // X
        private const float HalfLength = 110f; // Z

        [MenuItem("Dragonfly Hunter/Build Marsh Run Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolder("Assets/Scenes");
            EnsureFolder(PrefabFolder);

            Material mud = MakeMaterial("MarshGround", new Color(0.36f, 0.42f, 0.22f));
            Material water = MakeMaterial("PondSurface", new Color(0.20f, 0.42f, 0.45f));
            Material betterWater = MakeMaterial("BetterPondSurface", new Color(0.18f, 0.55f, 0.62f));
            Material lilyPad = MakeMaterial("LilyPad", new Color(0.30f, 0.62f, 0.28f));
            Material reed = MakeMaterial("Reeds", new Color(0.35f, 0.60f, 0.25f));
            Material beacon = MakeMaterial("GoalBeacon", new Color(0.55f, 0.95f, 1f), unlit: true);
            Material birdMat = MakeMaterial("Bird", new Color(0.22f, 0.20f, 0.20f));
            Material dragonflyBody = MakeMaterial("DragonflyBody", new Color(0.10f, 0.55f, 0.65f));
            Material dragonflyEyes = MakeMaterial("DragonflyEyes", new Color(0.15f, 0.25f, 0.70f));
            Material wing = MakeMaterial("DragonflyWing", new Color(0.85f, 0.92f, 0.95f));
            Material flyMat = MakeMaterial("Fly", new Color(0.10f, 0.10f, 0.10f));
            Material leadMat = MakeMaterial("LeadMarker", new Color(1f, 0.85f, 0.2f), unlit: true);
            Material burstMat = MakeMaterial("CatchBurst", new Color(1f, 0.95f, 0.6f), unlit: true);

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.intensity = 1.2f;
            sun.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            BuildMarsh(mud, water, lilyPad, reed);
            BuildGoalPond(betterWater, lilyPad, beacon);

            var systems = new GameObject("RunSystems");
            systems.AddComponent<RunState>();
            systems.AddComponent<FlightHUD>();

            GameObject marker = Visual(PrimitiveType.Sphere, null, leadMat, "LeadMarker");
            marker.transform.localScale = Vector3.one * 0.35f;

            DragonflyController dragonfly = FlightTestSceneBuilder.BuildDragonfly(dragonflyBody, dragonflyEyes, wing, marker.transform, burstMat);
            dragonfly.transform.position = new Vector3(0f, 3f, -HalfLength + 12f);
            dragonfly.transform.rotation = Quaternion.identity; // facing north, toward the better pond
            dragonfly.gameObject.AddComponent<DragonflyHunger>();

            Vector2 arena = new Vector2(HalfWidth - 2f, HalfLength - 2f);
            var so = new SerializedObject(dragonfly);
            so.FindProperty("arenaHalfSize").vector2Value = arena;
            so.ApplyModifiedPropertiesWithoutUndo();

            Camera cam = FlightTestSceneBuilder.BuildChaseCamera(dragonfly);
            AttachThreatFeedback(systems, cam, null, cam.GetComponent<ChaseCamera>());

            // Flies along the whole route so there is always food ahead.
            FlyPrey flyPrefab = FlightTestSceneBuilder.BuildFlyPrefab(flyMat, wing);
            MakeFlySpawner(flyPrefab, -65f);
            MakeFlySpawner(flyPrefab, -10f);
            MakeFlySpawner(flyPrefab, 45f);

            // One of each rare gene carrier, anywhere along the route, on top of the common flies.
            RarePreyPrefabBuilder.AddAdultRareSpawners(new Vector3(0f, 4f, -10f), new Vector3(HalfWidth - 8f, 3f, 80f));

            // Two birds guard the middle of the marsh.
            BirdPredator birdPrefab = NetworkPrefabBuilder.BuildBirdPrefab(birdMat);
            MakeBirdSpawner(birdPrefab, new Vector3(-8f, 18f, -30f), new Vector3(10f, 18f, 35f));

            // Local two-player: Host / Join swaps the scene dragonfly for one networked player each.
            GameObject player = NetworkPrefabBuilder.BuildPlayerPrefab(dragonflyBody, dragonflyEyes, wing, leadMat, burstMat,
                                                                       dragonfly.transform.position, arena);
            NetworkPrefabBuilder.AddNetworkManager(player, flyPrefab, birdPrefab,
                AssetDatabase.LoadAssetAtPath<FlyPrey>(PrefabFolder + "/SpeedyHorsefly.prefab"),
                AssetDatabase.LoadAssetAtPath<FlyPrey>(PrefabFolder + "/GlowingMoth.prefab"));
            NetworkPrefabBuilder.AddConnectUI(dragonfly, marker);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();

            Debug.Log("Dragonfly Hunter: built " + ScenePath + ". For the full loop, play NymphTest; this scene loads when you molt.");
        }

        private static void BuildMarsh(Material mud, Material water, Material lilyPad, Material reed)
        {
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "MarshGround";
            ground.transform.localScale = new Vector3(HalfWidth * 0.2f, 1f, HalfLength * 0.2f);
            ground.GetComponent<Renderer>().sharedMaterial = mud;

            // Birth pond at the south end.
            MakeWaterDisc("BirthPond", water, new Vector3(0f, 0.02f, -HalfLength + 15f), 26f);

            var rng = new System.Random(4321);
            float Range(float min, float max) => min + (float)rng.NextDouble() * (max - min);

            // Puddles with lily pads along the way.
            var puddles = new GameObject("Puddles").transform;
            for (int i = 0; i < 7; i++)
            {
                Vector3 c = new Vector3(Range(-28f, 28f), 0.02f, Range(-75f, 70f));
                GameObject p = MakeWaterDisc("Puddle", water, c, Range(8f, 16f));
                p.transform.SetParent(puddles, true);
                GameObject pad = Visual(PrimitiveType.Cylinder, puddles, lilyPad, "LilyPad");
                pad.transform.position = c + new Vector3(Range(-2f, 2f), 0.04f, Range(-2f, 2f));
                float size = Range(2f, 4f);
                pad.transform.localScale = new Vector3(size, 0.03f, size);
            }

            // Reed clumps: obstacles, and something to weave through when a bird dives.
            var reeds = new GameObject("Reeds").transform;
            for (int clump = 0; clump < 26; clump++)
            {
                Vector3 centre = new Vector3(Range(-36f, 36f), 0f, Range(-95f, 95f));
                for (int i = 0; i < 8; i++)
                {
                    GameObject stalk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    stalk.name = "Reed";
                    stalk.transform.SetParent(reeds, false);
                    float h = Range(3f, 10f);
                    stalk.transform.position = centre + new Vector3(Range(-2f, 2f), h, Range(-2f, 2f));
                    stalk.transform.localScale = new Vector3(0.25f, h, 0.25f);
                    stalk.GetComponent<Renderer>().sharedMaterial = reed;
                }
            }
        }

        private static void BuildGoalPond(Material water, Material lilyPad, Material beacon)
        {
            Vector3 centre = new Vector3(0f, 0f, HalfLength - 18f);

            var root = new GameObject("BetterPond");
            root.transform.position = centre;

            GameObject surface = MakeWaterDisc("Surface", water, centre + Vector3.up * 0.03f, 30f);
            surface.transform.SetParent(root.transform, true);

            for (int i = 0; i < 5; i++)
            {
                float a = i * Mathf.PI * 2f / 5f;
                GameObject pad = Visual(PrimitiveType.Cylinder, root.transform, lilyPad, "LilyPad");
                pad.transform.position = centre + new Vector3(Mathf.Cos(a) * 8f, 0.06f, Mathf.Sin(a) * 8f);
                pad.transform.localScale = new Vector3(4f, 0.03f, 4f);
            }

            // A tall light column so the goal is visible from the start of the marsh.
            GameObject column = Visual(PrimitiveType.Cylinder, root.transform, beacon, "Beacon");
            column.transform.position = centre + Vector3.up * 30f;
            column.transform.localScale = new Vector3(0.8f, 30f, 0.8f);

            var trigger = root.AddComponent<BoxCollider>();
            trigger.isTrigger = true;
            trigger.center = new Vector3(0f, 5f, 0f);
            trigger.size = new Vector3(28f, 10f, 28f);
            root.AddComponent<GoalPond>();
        }

        private static GameObject MakeWaterDisc(string name, Material mat, Vector3 position, float diameter)
        {
            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(disc.GetComponent<Collider>());
            disc.name = name;
            disc.transform.position = position;
            disc.transform.localScale = new Vector3(diameter, 0.01f, diameter);
            disc.GetComponent<Renderer>().sharedMaterial = mat;
            return disc;
        }

        private static void MakeFlySpawner(FlyPrey prefab, float z)
        {
            var go = new GameObject("FlySpawner");
            var spawner = go.AddComponent<FlySpawner>();
            var so = new SerializedObject(spawner);
            so.FindProperty("flyPrefab").objectReferenceValue = prefab;
            so.FindProperty("targetCount").intValue = 5;
            so.FindProperty("areaCentre").vector3Value = new Vector3(0f, 4f, z);
            so.FindProperty("areaHalfSize").vector3Value = new Vector3(HalfWidth - 8f, 3f, 25f);
            so.FindProperty("minDistanceFromPlayer").floatValue = 8f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void MakeBirdSpawner(BirdPredator prefab, params Vector3[] circleCentres)
        {
            var spawner = new GameObject("BirdSpawner").AddComponent<BirdSpawner>();
            var so = new SerializedObject(spawner);
            so.FindProperty("birdPrefab").objectReferenceValue = prefab;
            SerializedProperty centres = so.FindProperty("circleCentres");
            centres.arraySize = circleCentres.Length;
            for (int i = 0; i < circleCentres.Length; i++) centres.GetArrayElementAtIndex(i).vector3Value = circleCentres[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
