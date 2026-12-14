using System.Collections.Generic;
using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using DragonflyHunter.Nymph;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEngine;
using static DragonflyHunter.EditorTools.SceneBuildUtils;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// The playable moth's pieces for MarshRun: the larva, the local adult, the networked adult prefab, and the
    /// meadow it lives in (grass stems to weave through, leaves for the larva, nectar flowers, one rare bloom and
    /// the host plant). Called by <see cref="MarshRunSceneBuilder"/>.
    /// </summary>
    public static class MothBuilder
    {
        public const string NetworkMothPath = PrefabFolder + "/NetworkMoth.prefab";

        public static Material BodyMaterial => MakeMaterial("MothBody", new Color(0.55f, 0.45f, 0.32f));
        public static Material WingMaterial => MakeMaterial("MothWing", new Color(0.80f, 0.72f, 0.55f));

        /// <summary>A plump body, feathery antennae and two broad, slow-beating wings on a pivoting model.</summary>
        public static Transform BuildModel(Transform root, Material body, Material wing)
        {
            var model = new GameObject("Model").transform;
            model.SetParent(root, false);

            GameObject thorax = Visual(PrimitiveType.Capsule, model, body, "Body");
            thorax.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            thorax.transform.localScale = new Vector3(0.14f, 0.2f, 0.14f);
            GameObject head = Visual(PrimitiveType.Sphere, model, body, "Head");
            head.transform.localPosition = new Vector3(0f, 0.02f, 0.2f);
            head.transform.localScale = Vector3.one * 0.11f;
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject antenna = Visual(PrimitiveType.Cube, model, body, "Antenna");
                antenna.transform.localPosition = new Vector3(side * 0.04f, 0.08f, 0.3f);
                antenna.transform.localRotation = Quaternion.Euler(-35f, side * 20f, 0f);
                antenna.transform.localScale = new Vector3(0.015f, 0.015f, 0.16f);
            }

            var fore = new List<Transform>();
            var hind = new List<Transform>();
            fore.Add(MakeWing(model, wing, -1f, 0.04f, 0.42f, 0.32f));
            fore.Add(MakeWing(model, wing, 1f, 0.04f, 0.42f, 0.32f));
            hind.Add(MakeWing(model, wing, -1f, -0.12f, 0.32f, 0.24f));
            hind.Add(MakeWing(model, wing, 1f, -0.12f, 0.32f, 0.24f));
            var flap = model.gameObject.AddComponent<WingFlap>();
            SetRefArray(flap, "foreWings", fore);
            SetRefArray(flap, "hindWings", hind);
            var so = new SerializedObject(flap);
            so.FindProperty("flapsPerSecond").floatValue = 6f; // slow, fluttery beats
            so.FindProperty("amplitudeDegrees").floatValue = 45f;
            so.ApplyModifiedPropertiesWithoutUndo();
            return model;
        }

        private static Transform MakeWing(Transform model, Material mat, float side, float z, float span, float depth)
        {
            var pivot = new GameObject(side < 0 ? "WingPivotL" : "WingPivotR").transform;
            pivot.SetParent(model, false);
            pivot.localPosition = new Vector3(side * 0.06f, 0.06f, z);
            GameObject blade = Visual(PrimitiveType.Cube, pivot, mat, "Wing");
            blade.transform.localPosition = new Vector3(side * span * 0.5f, 0f, 0f);
            blade.transform.localScale = new Vector3(span, 0.01f, depth);
            return pivot;
        }

        /// <summary>A moth body with physics and flight: shared by the local adult and the network prefab.</summary>
        private static MothController BuildFlyer(string name, Vector2 arenaHalfSize)
        {
            var root = new GameObject(name);
            var rb = root.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.mass = 0.2f;
            // Small, so it slips between grass stems a dragonfly would clip.
            var col = root.AddComponent<SphereCollider>();
            col.radius = 0.18f;
            Transform model = BuildModel(root.transform, BodyMaterial, WingMaterial);
            var controller = root.AddComponent<MothController>();
            var so = new SerializedObject(controller);
            so.FindProperty("arenaHalfSize").vector2Value = arenaHalfSize;
            so.FindProperty("model").objectReferenceValue = model;
            so.ApplyModifiedPropertiesWithoutUndo();
            return controller;
        }

        /// <summary>The offline adult moth, off until a moth lineage molts.</summary>
        public static MothController BuildLocalAdult(Vector3 position, Vector2 arenaHalfSize)
        {
            MothController controller = BuildFlyer("Moth", arenaHalfSize);
            controller.transform.position = position;
            controller.gameObject.AddComponent<MothAdultBody>();
            controller.gameObject.AddComponent<LocalPlayerBug>(); // NPC dragonflies sense and hunt it
            controller.gameObject.SetActive(false);
            return controller;
        }

        /// <summary>The networked adult moth: owner-authoritative movement, flight switched on for the owner only.</summary>
        public static GameObject BuildNetworkPrefab(Vector3 spawnPosition, Vector2 arenaHalfSize)
        {
            EnsureFolder(PrefabFolder);
            MothController controller = BuildFlyer("NetworkMoth", arenaHalfSize);
            GameObject root = controller.gameObject;
            root.transform.position = spawnPosition;
            controller.enabled = false;

            root.AddComponent<NetworkObject>();
            var sync = root.AddComponent<NetworkTransform>();
            sync.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            sync.SyncScaleX = sync.SyncScaleY = sync.SyncScaleZ = false;
            // The model child carries the bank and pitch.
            var modelSync = root.transform.Find("Model").gameObject.AddComponent<NetworkTransform>();
            modelSync.AuthorityMode = NetworkTransform.AuthorityModes.Owner;
            modelSync.InLocalSpace = true;
            modelSync.SyncPositionX = modelSync.SyncPositionY = modelSync.SyncPositionZ = false;
            modelSync.SyncScaleX = modelSync.SyncScaleY = modelSync.SyncScaleZ = false;
            root.AddComponent<NetworkMoth>();
            root.AddComponent<PlayerCombat>();

            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, NetworkMothPath);
            Object.DestroyImmediate(root);
            return saved;
        }

        /// <summary>The caterpillar: a row of segments that crawls through the meadow grass.</summary>
        public static MothLarvaController BuildLarva(Vector3 position)
        {
            Material skin = MakeMaterial("MothLarva", new Color(0.50f, 0.75f, 0.30f));
            Material spots = MakeMaterial("MothLarvaSpots", new Color(0.95f, 0.85f, 0.35f));
            var root = new GameObject("MothLarva");
            root.transform.position = position;
            for (int i = 0; i < 6; i++)
            {
                GameObject seg = Visual(PrimitiveType.Sphere, root.transform, i == 0 ? spots : skin, i == 0 ? "Head" : "Segment");
                float size = i == 0 ? 0.24f : 0.26f - i * 0.015f;
                seg.transform.localPosition = new Vector3(0f, 0.05f, 0.3f - i * 0.17f);
                seg.transform.localScale = new Vector3(size, size * 0.85f, size);
            }
            var larva = root.AddComponent<MothLarvaController>();
            root.SetActive(false);
            return larva;
        }

        /// <summary>
        /// The meadow: tall grass stems with colliders (a small moth weaves between them), leaves for the larva,
        /// nectar flowers, one rare bloom and the host plant. Returns the host plant for the HUD.
        /// </summary>
        public static HostPlant BuildMeadow(Vector3 centre, Vector2 halfSize, MothLife life, MothLarvaController larva)
        {
            var root = new GameObject("Meadow").transform;
            Material grass = MakeMaterial("MeadowStem", new Color(0.50f, 0.68f, 0.28f));
            Material leaf = MakeMaterial("MeadowLeaf", new Color(0.30f, 0.62f, 0.22f));
            Material petal = MakeMaterial("NectarPetal", new Color(1f, 0.85f, 0.35f));
            Material rarePetal = MakeGlowMaterial("RareBloomPetal", new Color(0.85f, 0.4f, 1f), new Color(0.6f, 0.2f, 0.9f));
            Material stemMat = MakeMaterial("FlowerStem", new Color(0.25f, 0.5f, 0.2f));
            Material bush = MakeMaterial("HostPlant", new Color(0.20f, 0.42f, 0.18f));
            var rng = new System.Random(4242);
            float Range(float half) => ((float)rng.NextDouble() * 2f - 1f) * half;

            // Grass stems, tall enough to fly between.
            for (int i = 0; i < 70; i++)
            {
                GameObject stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                stem.name = "GrassStem";
                stem.transform.SetParent(root, false);
                stem.GetComponent<Renderer>().sharedMaterial = grass;
                float h = 1f + (float)rng.NextDouble() * 1.6f;
                stem.transform.position = new Vector3(centre.x + Range(halfSize.x), h, centre.z + Range(halfSize.y));
                stem.transform.localScale = new Vector3(0.07f, h, 0.07f);
            }

            // Leaves on the ground for the larva.
            for (int i = 0; i < 14; i++)
            {
                var food = new GameObject("Leaf").AddComponent<LeafFood>();
                food.transform.SetParent(root, false);
                food.transform.position = new Vector3(centre.x + Range(halfSize.x - 1f), 0.08f, centre.z + Range(halfSize.y - 1f));
                GameObject blade = Visual(PrimitiveType.Sphere, food.transform, leaf, "Blade");
                blade.transform.localScale = new Vector3(0.55f, 0.06f, 0.35f);
                blade.transform.localRotation = Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f);
                SetRef(food, "larva", larva);
                SetRef(food, "life", life);
                SetRef(food, "visual", blade);
            }

            // Nectar flowers at different heights, and one rare bloom.
            for (int i = 0; i < 9; i++) MakeFlower(root, centre, halfSize, Range, rng, petal, stemMat, life, rare: false);
            MakeFlower(root, centre, halfSize, Range, rng, rarePetal, stemMat, life, rare: true);

            // The host plant at the meadow's far corner.
            var host = new GameObject("HostPlant").AddComponent<HostPlant>();
            host.transform.SetParent(root, false);
            host.transform.position = new Vector3(centre.x - halfSize.x + 3f, 1.2f, centre.z + halfSize.y - 3f);
            GameObject crown = Visual(PrimitiveType.Sphere, host.transform, bush, "Crown");
            crown.transform.localScale = new Vector3(2.4f, 2f, 2.4f);
            SetRef(host, "life", life);
            return host;
        }

        private static void MakeFlower(Transform root, Vector3 centre, Vector2 halfSize, System.Func<float, float> range,
                                       System.Random rng, Material petalMat, Material stemMat, MothLife life, bool rare)
        {
            float h = 0.8f + (float)rng.NextDouble() * (rare ? 0.6f : 1.6f);
            var flower = new GameObject(rare ? "RareBloom" : "NectarFlower").AddComponent<NectarFlower>();
            flower.transform.SetParent(root, false);
            flower.transform.position = new Vector3(centre.x + range(halfSize.x - 2f), h, centre.z + range(halfSize.y - 2f));
            GameObject stem = Visual(PrimitiveType.Cylinder, flower.transform, stemMat, "Stem");
            stem.transform.localPosition = new Vector3(0f, -h * 0.5f, 0f);
            stem.transform.localScale = new Vector3(0.05f, h * 0.5f, 0.05f);
            GameObject petals = Visual(PrimitiveType.Sphere, flower.transform, petalMat, "Petals");
            petals.transform.localScale = rare ? new Vector3(0.8f, 0.25f, 0.8f) : new Vector3(0.55f, 0.18f, 0.55f);
            SetRef(flower, "life", life);
            SetRef(flower, "petals", petals);
            if (rare)
            {
                var so = new SerializedObject(flower);
                so.FindProperty("rareBloom").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
        }
    }
}
