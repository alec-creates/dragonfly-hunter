using System.Collections.Generic;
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
    /// Builds the greybox FlightTest scene for Milestone 2: a pond at dragonfly scale with huge
    /// lily pads and reeds, the adult dragonfly, a chase camera, and flies to catch.
    /// Menu: Dragonfly Hunter > Build Flight Test Scene. Safe to run again.
    /// </summary>
    public static class FlightTestSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/FlightTest.unity";

        [MenuItem("Dragonfly Hunter/Build Flight Test Scene")]
        public static void Build()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

            EnsureFolder("Assets/Scenes");
            EnsureFolder(PrefabFolder);

            Material water = MakeMaterial("PondSurface", new Color(0.20f, 0.42f, 0.45f));
            Material lilyPad = MakeMaterial("LilyPad", new Color(0.30f, 0.62f, 0.28f));
            Material reed = MakeMaterial("Reeds", new Color(0.35f, 0.60f, 0.25f));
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

            BuildPond(water, lilyPad, reed);

            var systems = new GameObject("RunSystems");
            systems.AddComponent<RunState>();
            systems.AddComponent<FlightHUD>();

            GameObject marker = Visual(PrimitiveType.Sphere, null, leadMat, "LeadMarker");
            marker.transform.localScale = Vector3.one * 0.35f;

            DragonflyController dragonfly = BuildDragonfly(dragonflyBody, dragonflyEyes, wing, marker.transform, burstMat);

            Camera cam = BuildChaseCamera(dragonfly);
            AttachThreatFeedback(systems, cam, null, cam.GetComponent<ChaseCamera>());

            FlyPrey flyPrefab = BuildFlyPrefab(flyMat, wing);
            var spawner = new GameObject("FlySpawner").AddComponent<FlySpawner>();
            SetRef(spawner, "flyPrefab", flyPrefab);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();

            Debug.Log("Dragonfly Hunter: built " + ScenePath + ". Press Play, click the Game view to capture the mouse. " +
                      "Mouse to aim, WASD to fly, Space/Ctrl up/down, Shift to dart.");
        }

        internal static Camera BuildChaseCamera(DragonflyController dragonfly)
        {
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.62f, 0.80f, 0.90f);
            cam.nearClipPlane = 0.05f;
            cam.farClipPlane = 400f;
            camGo.AddComponent<AudioListener>();
            camGo.transform.position = dragonfly.transform.position - dragonfly.transform.forward * 4.5f + Vector3.up * 1.2f;
            camGo.AddComponent<ChaseCamera>().SetTarget(dragonfly);
            return cam;
        }

        private static void BuildPond(Material water, Material lilyPad, Material reed)
        {
            GameObject surface = GameObject.CreatePrimitive(PrimitiveType.Plane);
            surface.name = "PondSurface";
            surface.transform.localScale = new Vector3(10f, 1f, 10f); // 100 x 100 m
            surface.GetComponent<Renderer>().sharedMaterial = water;

            // Fixed seed so the level is the same every rebuild.
            var rng = new System.Random(1234);
            float Range(float min, float max) => min + (float)rng.NextDouble() * (max - min);

            var pads = new GameObject("LilyPads").transform;
            for (int i = 0; i < 22; i++)
            {
                GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                pad.name = "LilyPad";
                pad.transform.SetParent(pads, false);
                float size = Range(2.5f, 6f);
                pad.transform.position = new Vector3(Range(-40f, 40f), 0.05f, Range(-40f, 40f));
                pad.transform.localScale = new Vector3(size, 0.05f, size);
                pad.GetComponent<Renderer>().sharedMaterial = lilyPad;
            }

            // Reed clumps: tall obstacles to weave through. Colliders stay on so you can crash into them.
            var reeds = new GameObject("Reeds").transform;
            for (int clump = 0; clump < 12; clump++)
            {
                Vector3 centre = new Vector3(Range(-38f, 38f), 0f, Range(-38f, 38f));
                for (int i = 0; i < 9; i++)
                {
                    GameObject stalk = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    stalk.name = "Reed";
                    stalk.transform.SetParent(reeds, false);
                    float h = Range(3f, 9f);
                    stalk.transform.position = centre + new Vector3(Range(-2f, 2f), h, Range(-2f, 2f));
                    stalk.transform.localScale = new Vector3(0.25f, h, 0.25f);
                    stalk.GetComponent<Renderer>().sharedMaterial = reed;
                }
            }
        }

        internal static DragonflyController BuildDragonfly(Material bodyMat, Material eyeMat, Material wingMat,
                                                          Transform leadMarker, Material burstMat)
        {
            var root = new GameObject("Dragonfly");
            root.transform.position = new Vector3(0f, 3f, -20f);

            var col = root.AddComponent<CapsuleCollider>();
            col.direction = 2;
            col.radius = 0.2f;
            col.height = 1.2f;
            root.AddComponent<Rigidbody>();

            Transform model = BuildDragonflyModel(root.transform, bodyMat, eyeMat, wingMat);

            var controller = root.AddComponent<DragonflyController>();
            SetRef(controller, "model", model);

            var assist = root.AddComponent<InterceptAssist>();
            SetRef(assist, "leadMarker", leadMarker);

            var catcher = root.AddComponent<DragonflyCatcher>();
            SetRef(catcher, "burstMaterial", burstMat);
            root.AddComponent<AudioSource>().playOnAwake = false;

            return controller;
        }

        /// <summary>
        /// The dragonfly's body: thorax, head, abdomen and four flapping wings on a "Model" child, so the model can
        /// bank and pitch without turning the root. Shared by the player and the NPC dragonflies.
        /// </summary>
        internal static Transform BuildDragonflyModel(Transform root, Material bodyMat, Material eyeMat, Material wingMat)
        {
            // Model is a child so it can bank and pitch without turning the physics body.
            var model = new GameObject("Model").transform;
            model.SetParent(root, false);

            GameObject thorax = Visual(PrimitiveType.Capsule, model, bodyMat, "Thorax");
            thorax.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            thorax.transform.localScale = new Vector3(0.22f, 0.3f, 0.22f);

            GameObject head = Visual(PrimitiveType.Sphere, model, eyeMat, "Head");
            head.transform.localPosition = new Vector3(0f, 0.02f, 0.38f);
            head.transform.localScale = new Vector3(0.3f, 0.22f, 0.22f);

            GameObject tail = Visual(PrimitiveType.Cube, model, bodyMat, "Abdomen");
            tail.transform.localPosition = new Vector3(0f, 0f, -0.75f);
            tail.transform.localScale = new Vector3(0.07f, 0.07f, 1.1f);

            var fore = new List<Transform>();
            var hind = new List<Transform>();
            fore.Add(MakeWing(model, wingMat, -1f, 0.12f));
            fore.Add(MakeWing(model, wingMat, 1f, 0.12f));
            hind.Add(MakeWing(model, wingMat, -1f, -0.12f));
            hind.Add(MakeWing(model, wingMat, 1f, -0.12f));

            var flap = model.gameObject.AddComponent<WingFlap>();
            SetRefArray(flap, "foreWings", fore);
            SetRefArray(flap, "hindWings", hind);
            // Style B: the Blender-modelled pieces replace these primitives' meshes when the body wakes.
            model.gameObject.AddComponent<CreatureMeshSkin>().Configure(CreatureKind.Dragonfly);
            return model;
        }

        private static Transform MakeWing(Transform model, Material mat, float side, float z)
        {
            var pivot = new GameObject(side < 0 ? "WingPivotL" : "WingPivotR").transform;
            pivot.SetParent(model, false);
            pivot.localPosition = new Vector3(side * 0.08f, 0.1f, z);

            GameObject blade = Visual(PrimitiveType.Cube, pivot, mat, "Wing");
            blade.transform.localPosition = new Vector3(side * 0.55f, 0f, 0f);
            blade.transform.localScale = new Vector3(1.0f, 0.01f, 0.2f);
            return pivot;
        }

        internal static FlyPrey BuildFlyPrefab(Material bodyMat, Material wingMat)
        {
            var root = new GameObject("Fly");
            var col = root.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = 0.3f;
            var body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            NetworkPrefabBuilder.MakeHostDriven(root); // the host runs the fly; MarshRun clients only show it
            root.AddComponent<FlyPrey>();

            GameObject b = Visual(PrimitiveType.Sphere, root.transform, bodyMat, "Body");
            b.transform.localScale = new Vector3(0.18f, 0.15f, 0.25f);
            GameObject w = Visual(PrimitiveType.Cube, root.transform, wingMat, "Wings");
            w.transform.localPosition = new Vector3(0f, 0.08f, 0f);
            w.transform.localScale = new Vector3(0.4f, 0.01f, 0.12f);

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, PrefabFolder + "/Fly.prefab");
            Object.DestroyImmediate(root);
            return saved.GetComponent<FlyPrey>();
        }
    }
}
