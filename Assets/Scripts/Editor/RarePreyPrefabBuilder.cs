using System.Collections.Generic;
using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.Nymph;
using UnityEditor;
using UnityEngine;
using static DragonflyHunter.EditorTools.SceneBuildUtils;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Builds the four rare prey prefabs that carry an unlockable gene, and the single-prey spawners
    /// the scene builders drop into NymphTest and MarshRun. Menu: Dragonfly Hunter > Build Rare Prey Prefabs.
    /// Safe to run again: it overwrites the prefabs and materials it made before, keeping their GUIDs.
    /// </summary>
    public static class RarePreyPrefabBuilder
    {
        // Rare prey come back slowly after being eaten, so each one still feels like a find.
        private const float RareRespawnDelay = 25f;

        [MenuItem("Dragonfly Hunter/Build Rare Prey Prefabs")]
        public static void BuildAll()
        {
            BuildArmoredBeetleLarva();
            BuildSwiftMinnow();
            BuildSpeedyHorsefly();
            BuildGlowingMoth();
            AssetDatabase.SaveAssets();
            Debug.Log("Dragonfly Hunter: built the four rare prey prefabs in " + PrefabFolder + ".");
        }

        /// <summary>Adds one spawner per rare nymph prey under the pond root, so they spawn around its centre.</summary>
        public static void AddNymphRareSpawners(Transform pond)
        {
            MakePreySpawner("RareSpawner_ArmoredBeetleLarva", BuildArmoredBeetleLarva(), pond);
            MakePreySpawner("RareSpawner_SwiftMinnow", BuildSwiftMinnow(), pond);
        }

        /// <summary>Adds one spawner per rare adult prey over the given stretch of marsh. Call while building MarshRun.</summary>
        public static void AddAdultRareSpawners(Vector3 areaCentre, Vector3 areaHalfSize)
        {
            MakeFlySpawner("RareSpawner_SpeedyHorsefly", BuildSpeedyHorsefly(), areaCentre, areaHalfSize);
            MakeFlySpawner("RareSpawner_GlowingMoth", BuildGlowingMoth(), areaCentre, areaHalfSize);
        }

        public static Prey BuildArmoredBeetleLarva()
        {
            Material shell = MakeShinyMaterial("RareBeetleShell", new Color(0.72f, 0.45f, 0.18f), 0.9f, 0.75f);
            Material plate = MakeShinyMaterial("RareBeetlePlate", new Color(0.45f, 0.26f, 0.10f), 0.85f, 0.6f);

            var root = new GameObject("ArmoredBeetleLarva");
            var col = root.AddComponent<SphereCollider>();
            col.radius = 0.4f;
            root.AddComponent<Rigidbody>();
            var prey = root.AddComponent<Prey>();
            root.AddComponent<ReedHuggerMotion>();
            ConfigurePrey(prey, 6, 14f);

            // Three fat segments with raised plates make a chunky, armoured silhouette next to a tadpole.
            for (int i = 0; i < 3; i++)
            {
                float z = 0.3f - i * 0.3f;
                float w = 0.62f - i * 0.08f;
                GameObject seg = Visual(PrimitiveType.Sphere, root.transform, shell, "Segment" + i);
                seg.transform.localPosition = new Vector3(0f, 0f, z);
                seg.transform.localScale = new Vector3(w, 0.38f, 0.42f);
                GameObject ridge = Visual(PrimitiveType.Cube, root.transform, plate, "Plate" + i);
                ridge.transform.localPosition = new Vector3(0f, 0.17f, z);
                ridge.transform.localScale = new Vector3(w * 0.9f, 0.08f, 0.16f);
            }
            GameObject head = Visual(PrimitiveType.Sphere, root.transform, plate, "Head");
            head.transform.localPosition = new Vector3(0f, 0f, 0.55f);
            head.transform.localScale = new Vector3(0.36f, 0.28f, 0.28f);
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject mandible = Visual(PrimitiveType.Cube, root.transform, plate, "Mandible");
                mandible.transform.localPosition = new Vector3(side * 0.1f, -0.02f, 0.72f);
                mandible.transform.localRotation = Quaternion.Euler(0f, -side * 25f, 0f);
                mandible.transform.localScale = new Vector3(0.05f, 0.05f, 0.18f);
            }

            AddGene(root, EvolutionCatalog.ChitinPlatingId, "Armored Beetle Larva");
            return SavePrefab(root, "ArmoredBeetleLarva").GetComponent<Prey>();
        }

        public static Prey BuildSwiftMinnow()
        {
            Material scales = MakeShinyMaterial("RareMinnowScales", new Color(0.82f, 0.86f, 0.92f), 0.95f, 0.95f);
            Material fin = MakeShinyMaterial("RareMinnowFin", new Color(0.55f, 0.75f, 0.90f), 0.7f, 0.9f);
            Material eye = MakeMaterial("RareMinnowEye", new Color(0.05f, 0.05f, 0.05f));

            var root = new GameObject("SwiftMinnow");
            var col = root.AddComponent<SphereCollider>();
            col.radius = 0.3f;
            root.AddComponent<Rigidbody>();
            var prey = root.AddComponent<Prey>();
            root.AddComponent<BurstSwimmerMotion>();
            ConfigurePrey(prey, 6, 10f);

            // Long, thin and pointed: reads as fast at a glance.
            GameObject body = Visual(PrimitiveType.Capsule, root.transform, scales, "Body");
            body.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            body.transform.localScale = new Vector3(0.22f, 0.45f, 0.3f);
            GameObject tail = Visual(PrimitiveType.Cube, root.transform, fin, "TailFin");
            tail.transform.localPosition = new Vector3(0f, 0f, -0.52f);
            tail.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            tail.transform.localScale = new Vector3(0.2f, 0.2f, 0.03f);
            GameObject dorsal = Visual(PrimitiveType.Cube, root.transform, fin, "DorsalFin");
            dorsal.transform.localPosition = new Vector3(0f, 0.16f, -0.05f);
            dorsal.transform.localRotation = Quaternion.Euler(-30f, 0f, 0f);
            dorsal.transform.localScale = new Vector3(0.02f, 0.12f, 0.2f);
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject e = Visual(PrimitiveType.Sphere, root.transform, eye, "Eye");
                e.transform.localPosition = new Vector3(side * 0.09f, 0.04f, 0.3f);
                e.transform.localScale = Vector3.one * 0.06f;
            }

            AddGene(root, EvolutionCatalog.JetFinId, "Swift Minnow");
            return SavePrefab(root, "SwiftMinnow").GetComponent<Prey>();
        }

        public static FlyPrey BuildSpeedyHorsefly()
        {
            Material yellow = MakeShinyMaterial("RareHorseflyYellow", new Color(1f, 0.82f, 0.05f), 0.2f, 0.7f);
            Material black = MakeMaterial("RareHorseflyBlack", new Color(0.05f, 0.05f, 0.05f));
            Material eyes = MakeShinyMaterial("RareHorseflyEyes", new Color(0.1f, 0.85f, 0.35f), 0.6f, 0.9f);
            Material wing = MakeMaterial("DragonflyWing", new Color(0.85f, 0.92f, 0.95f));

            GameObject root = NewFlyRoot("SpeedyHorsefly", 0.4f, out FlyPrey fly);
            root.AddComponent<ZigZagFlightMotion>();
            ConfigureFly(fly, 6);

            // Bigger than a common fly, with bold bands so it pops against the marsh.
            GameObject body = Visual(PrimitiveType.Sphere, root.transform, yellow, "Body");
            body.transform.localScale = new Vector3(0.26f, 0.22f, 0.5f);
            for (int i = 0; i < 3; i++)
            {
                GameObject band = Visual(PrimitiveType.Cylinder, root.transform, black, "Stripe" + i);
                band.transform.localPosition = new Vector3(0f, 0f, -0.14f + i * 0.12f);
                band.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                band.transform.localScale = new Vector3(0.25f - Mathf.Abs(i - 1) * 0.04f, 0.025f, 0.21f);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject e = Visual(PrimitiveType.Sphere, root.transform, eyes, "Eye");
                e.transform.localPosition = new Vector3(side * 0.08f, 0.04f, 0.24f);
                e.transform.localScale = Vector3.one * 0.13f;
            }
            AddWings(root, wing, 0.45f, 0.12f, 0.05f, 26f, 35f);

            AddGene(root, EvolutionCatalog.TurboWingsId, "Speedy Horsefly");
            return SavePrefab(root, "SpeedyHorsefly").GetComponent<FlyPrey>();
        }

        public static FlyPrey BuildGlowingMoth()
        {
            Color glow = new Color(0.55f, 1f, 0.75f);
            Material body = MakeGlowMaterial("RareMothBody", new Color(0.85f, 1f, 0.85f), glow * 2.5f);
            Material wing = MakeGlowMaterial("RareMothWing", new Color(0.75f, 0.95f, 0.85f), glow * 1.2f);

            GameObject root = NewFlyRoot("GlowingMoth", 0.45f, out FlyPrey fly);
            var motion = root.AddComponent<GlowBobFlightMotion>();
            ConfigureFly(fly, 6);

            GameObject b = Visual(PrimitiveType.Capsule, root.transform, body, "Body");
            b.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            b.transform.localScale = new Vector3(0.16f, 0.2f, 0.16f);
            for (int side = -1; side <= 1; side += 2)
            {
                GameObject antenna = Visual(PrimitiveType.Cube, root.transform, body, "Antenna");
                antenna.transform.localPosition = new Vector3(side * 0.05f, 0.06f, 0.24f);
                antenna.transform.localRotation = Quaternion.Euler(-30f, side * 25f, 0f);
                antenna.transform.localScale = new Vector3(0.015f, 0.015f, 0.16f);
            }
            // Broad, soft wings with a slow flap: the opposite of the horsefly.
            AddWings(root, wing, 0.5f, 0.34f, 0.02f, 5f, 40f);

            var lightGo = new GameObject("Glow");
            lightGo.transform.SetParent(root.transform, false);
            var glowLight = lightGo.AddComponent<Light>();
            glowLight.type = LightType.Point;
            glowLight.color = glow;
            glowLight.range = 5f;
            glowLight.intensity = 3f;
            glowLight.shadows = LightShadows.None;
            SetRef(motion, "glowLight", glowLight);

            AddGene(root, EvolutionCatalog.LuminousSightId, "Glowing Moth");
            return SavePrefab(root, "GlowingMoth").GetComponent<FlyPrey>();
        }

        private static GameObject NewFlyRoot(string name, float radius, out FlyPrey fly)
        {
            var root = new GameObject(name);
            var col = root.AddComponent<SphereCollider>();
            col.isTrigger = true;
            col.radius = radius;
            var body = root.AddComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
            NetworkPrefabBuilder.MakeHostDriven(root); // the host runs rare flies too; clients only show them
            fly = root.AddComponent<FlyPrey>();
            return root;
        }

        private static void AddWings(GameObject root, Material mat, float span, float chord, float z, float flapsPerSecond, float amplitude)
        {
            var fore = new List<Transform>();
            var hind = new List<Transform>();
            for (int side = -1; side <= 1; side += 2)
            {
                fore.Add(MakeWing(root.transform, mat, side, z + chord * 0.4f, span, chord));
                hind.Add(MakeWing(root.transform, mat, side, z - chord * 0.4f, span * 0.85f, chord));
            }
            var flap = root.AddComponent<WingFlap>();
            SetRefArray(flap, "foreWings", fore);
            SetRefArray(flap, "hindWings", hind);
            var so = new SerializedObject(flap);
            so.FindProperty("flapsPerSecond").floatValue = flapsPerSecond;
            so.FindProperty("amplitudeDegrees").floatValue = amplitude;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Transform MakeWing(Transform parent, Material mat, float side, float z, float span, float chord)
        {
            var pivot = new GameObject(side < 0 ? "WingL" : "WingR").transform;
            pivot.SetParent(parent, false);
            pivot.localPosition = new Vector3(side * 0.08f, 0.1f, z);
            GameObject blade = Visual(PrimitiveType.Cube, pivot, mat, "Blade");
            blade.transform.localPosition = new Vector3(side * span * 0.5f, 0f, 0f);
            blade.transform.localScale = new Vector3(span, 0.01f, chord);
            return pivot;
        }

        private static void ConfigurePrey(Prey prey, int evolutionPoints, float growth)
        {
            var so = new SerializedObject(prey);
            so.FindProperty("evolutionPoints").intValue = evolutionPoints;
            so.FindProperty("growth").floatValue = growth;
            so.FindProperty("useCustomMovement").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureFly(FlyPrey fly, int evolutionPoints)
        {
            var so = new SerializedObject(fly);
            so.FindProperty("evolutionPoints").intValue = evolutionPoints;
            so.FindProperty("useCustomMovement").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void AddGene(GameObject root, string mutationId, string speciesName)
        {
            var gene = root.AddComponent<RarePreyGene>();
            var so = new SerializedObject(gene);
            so.FindProperty("mutationId").stringValue = mutationId;
            so.FindProperty("speciesName").stringValue = speciesName;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static GameObject SavePrefab(GameObject root, string name)
        {
            EnsureFolder(PrefabFolder);
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabFolder}/{name}.prefab");
            Object.DestroyImmediate(root);
            return saved;
        }

        private static void MakePreySpawner(string name, Prey prefab, Transform pond)
        {
            var spawner = new GameObject(name).AddComponent<PreySpawner>();
            spawner.transform.SetParent(pond, false);
            var so = new SerializedObject(spawner);
            so.FindProperty("preyPrefab").objectReferenceValue = prefab;
            so.FindProperty("targetCount").intValue = 1;
            so.FindProperty("respawnDelay").floatValue = RareRespawnDelay;
            so.FindProperty("minDistanceFromPlayer").floatValue = 7f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void MakeFlySpawner(string name, FlyPrey prefab, Vector3 areaCentre, Vector3 areaHalfSize)
        {
            var spawner = new GameObject(name).AddComponent<FlySpawner>();
            var so = new SerializedObject(spawner);
            so.FindProperty("flyPrefab").objectReferenceValue = prefab;
            so.FindProperty("targetCount").intValue = 1;
            so.FindProperty("respawnDelay").floatValue = RareRespawnDelay;
            so.FindProperty("areaCentre").vector3Value = areaCentre;
            so.FindProperty("areaHalfSize").vector3Value = areaHalfSize;
            so.FindProperty("minDistanceFromPlayer").floatValue = 12f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
