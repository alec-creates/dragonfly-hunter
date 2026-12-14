using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using DragonflyHunter.Nymph;
using DragonflyHunter.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static DragonflyHunter.EditorTools.SceneBuildUtils;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Builds MarshRun, the one live scene a whole life happens in. A life starts as a nymph in the pond sunk
    /// under the birth pond at the south end (the same pond as NymphTest, with its tadpoles, rare prey, reeds
    /// and fish). Molting in a reed bed brings the adult out right above it, among emergence reeds; it then eats
    /// flies, dodges diving birds, and lays eggs in the better pond at the north end, and the next generation
    /// hatches back in the pond. A moth lineage instead starts as a larva in the meadow grass west of the route,
    /// pupates in place, and as an adult sips nectar there and lays eggs on the host plant. A placeholder habitat
    /// zone marks where mantis nymphs (reeds) will live. The scene also carries the NetworkManager and the marsh
    /// panel for online play.
    /// Menu: Dragonfly Hunter > Build Marsh Run Scene. Safe to run again.
    /// </summary>
    public static class MarshRunSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/MarshRun.unity";
        private const float HalfWidth = 40f;   // X
        private const float HalfLength = 110f; // Z

        // The nymph pond sits this deep under the birth pond. The nymph's top-down camera rides about 14 m above
        // the nymph, so it stays under the marsh floor, which is one-sided and invisible from below.
        private const float PondDepth = 20f;
        private const float BirthPondZ = -HalfLength + 15f;
        private const float BirthPondDiameter = 34f;

        // The moth meadow, west of the route between the birth pond and the first birds.
        private static readonly Vector3 MeadowCentre = new Vector3(-24f, 0f, -40f);
        private static readonly Vector2 MeadowHalfSize = new Vector2(11f, 15f);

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
            FlightHUD flightHud = systems.AddComponent<FlightHUD>();
            NymphHUD nymphHud = systems.AddComponent<NymphHUD>();
            MothLife mothLife = systems.AddComponent<MothLife>();
            MothHUD mothHud = systems.AddComponent<MothHUD>();
            MothEscapeWatcher escape = systems.AddComponent<MothEscapeWatcher>();
            SetRef(escape, "life", mothLife);
            LocalCombat combat = systems.AddComponent<LocalCombat>();
            SetRef(systems.AddComponent<CombatHUD>(), "combat", combat);

            // The nymph pond under the birth pond, and reeds above its reed beds to climb out on.
            Vector3 pondCentre = new Vector3(0f, -PondDepth, BirthPondZ);
            GameObject nymph = NymphTestSceneBuilder.BuildPond(null, pondCentre, 3f, out _);
            BuildEmergenceReeds(reed, pondCentre);

            GameObject marker = Visual(PrimitiveType.Sphere, null, leadMat, "LeadMarker");
            marker.transform.localScale = Vector3.one * 0.35f;

            DragonflyController dragonfly = FlightTestSceneBuilder.BuildDragonfly(dragonflyBody, dragonflyEyes, wing, marker.transform, burstMat);
            dragonfly.transform.position = new Vector3(0f, 3f, -HalfLength + 12f);
            dragonfly.transform.rotation = Quaternion.identity; // facing north, toward the better pond
            dragonfly.gameObject.AddComponent<DragonflyHunger>();
            dragonfly.gameObject.AddComponent<DragonflyLifeBody>();
            dragonfly.gameObject.AddComponent<LocalPlayerBug>(); // NPCs sense the single-player dragonfly

            Vector2 arena = new Vector2(HalfWidth - 2f, HalfLength - 2f);
            var so = new SerializedObject(dragonfly);
            so.FindProperty("arenaHalfSize").vector2Value = arena;
            so.ApplyModifiedPropertiesWithoutUndo();

            // The moth: a larva in the meadow grass, and the adult it pupates into.
            MothLarvaController larva = MothBuilder.BuildLarva(MeadowCentre + Vector3.up * 0.15f);
            MothController moth = MothBuilder.BuildLocalAdult(MeadowCentre + Vector3.up * 3f, arena);
            HostPlant hostPlant = MothBuilder.BuildMeadow(MeadowCentre, MeadowHalfSize, mothLife, larva);
            SetRef(mothHud, "life", mothLife);
            SetRef(mothHud, "larva", larva);
            SetRef(mothHud, "hostPlant", hostPlant);

            // One camera: the chase camera for the adult, the top-down camera for the nymph.
            Camera cam = FlightTestSceneBuilder.BuildChaseCamera(dragonfly);
            ChaseCamera chase = cam.GetComponent<ChaseCamera>();
            TopDownCamera topDown = cam.gameObject.AddComponent<TopDownCamera>();
            topDown.SetTarget(nymph.transform);
            AttachThreatFeedback(systems, cam, topDown, chase);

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
            // NPC bugs: the host spawns them from the ecosystem plan.
            NpcBug npcDragonfly = NpcPrefabBuilder.BuildDragonfly(wing);
            NpcBug npcMoth = NpcPrefabBuilder.BuildMoth();
            NpcBug npcMantis = NpcPrefabBuilder.BuildMantis();
            GameObject networkMoth = MothBuilder.BuildNetworkPrefab(MeadowCentre + Vector3.up * 3f, arena);

            NetworkPrefabBuilder.AddNetworkManager(player, flyPrefab, birdPrefab, npcDragonfly, npcMoth, npcMantis,
                networkMoth.transform,
                AssetDatabase.LoadAssetAtPath<FlyPrey>(PrefabFolder + "/SpeedyHorsefly.prefab"),
                AssetDatabase.LoadAssetAtPath<FlyPrey>(PrefabFolder + "/GlowingMoth.prefab"));
            NetworkConnectUI connect = NetworkPrefabBuilder.AddConnectUI(dragonfly);
            SetRef(connect, "networkMothPrefab", networkMoth);

            LiveMarsh live = BuildLiveMarsh(pondCentre,
                new SpeciesSet(SpeciesId.Dragonfly, nymph, dragonfly.gameObject, 3f, new Object[] { marker },
                    new Behaviour[] { nymphHud, topDown }, new Behaviour[] { flightHud, chase }, new Behaviour[0]),
                new SpeciesSet(SpeciesId.Moth, larva.gameObject, moth.gameObject, 1.5f, new Object[0],
                    new Behaviour[] { topDown }, new Behaviour[] { chase }, new Behaviour[] { mothHud }));
            SetRef(connect, "liveMarsh", live);
            SetRef(mothLife, "liveMarsh", live);
            SetRef(mothHud, "liveMarsh", live);

            // The ecosystem planner decides how many NPCs of each species; the spawner puts them in their habitats.
            var ecosystem = new GameObject("EcosystemDirector").AddComponent<EcosystemDirector>();
            SetRef(ecosystem, "liveMarsh", live);
            BuildNpcSpawner(ecosystem, live, npcDragonfly, npcMoth, npcMantis);

            EditorSceneManager.SaveScene(scene, ScenePath);
            AddSceneToBuildSettings(ScenePath);
            AssetDatabase.SaveAssets();

            Debug.Log("Dragonfly Hunter: built " + ScenePath + ". Press Play: a life starts as a nymph in the pond under the birth pond, " +
                      "molts into the adult above it, and every new life starts back in the pond.");
        }

        /// <summary>One playable species' bodies and per-stage cameras and HUDs, for <see cref="LiveMarsh"/>.</summary>
        private readonly struct SpeciesSet
        {
            public readonly SpeciesId Species;
            public readonly GameObject Juvenile;
            public readonly GameObject Adult;
            public readonly float EmergenceHeight;
            public readonly Object[] AdultExtras;
            public readonly Behaviour[] JuvenileOnly;
            public readonly Behaviour[] AdultOnly;
            public readonly Behaviour[] BothStages;

            public SpeciesSet(SpeciesId species, GameObject juvenile, GameObject adult, float emergenceHeight, Object[] adultExtras,
                              Behaviour[] juvenileOnly, Behaviour[] adultOnly, Behaviour[] bothStages)
            {
                Species = species;
                Juvenile = juvenile;
                Adult = adult;
                EmergenceHeight = emergenceHeight;
                AdultExtras = adultExtras;
                JuvenileOnly = juvenileOnly;
                AdultOnly = adultOnly;
                BothStages = bothStages;
            }
        }

        /// <summary>
        /// The live marsh: each playable species' juvenile and adult bodies with the camera and HUD for each stage,
        /// the dragonfly nymph's habitat (the sunken pond), the moth larva's meadow grass, and a placeholder zone
        /// for mantis nymphs.
        /// </summary>
        private static LiveMarsh BuildLiveMarsh(Vector3 pondCentre, params SpeciesSet[] sets)
        {
            var root = new GameObject("LiveMarsh");
            var live = root.AddComponent<LiveMarsh>();

            float pondWidth = NymphTestSceneBuilder.PondHalf * 2f - 2f;
            HabitatZone pond = MakeHabitat(root.transform, "Habitat_DragonflyNymph_Pond", SpeciesId.Dragonfly, LifeStageId.Nymph,
                pondCentre + Vector3.up * (PondDepth * 0.5f), new Vector3(pondWidth, PondDepth, pondWidth), 0.5f, false);

            Material grass = MakeMaterial("MeadowGrass", new Color(0.55f, 0.70f, 0.30f));
            Vector3 meadow = MeadowCentre + Vector3.up;
            HabitatZone mothLarva = MakeHabitat(root.transform, "Habitat_MothLarva_Grass", SpeciesId.Moth, LifeStageId.Larva,
                meadow, new Vector3(MeadowHalfSize.x * 2f, 2f, MeadowHalfSize.y * 2f), 0.2f, false);
            GameObject patch = Visual(PrimitiveType.Cube, mothLarva.transform, grass, "GrassPatch");
            patch.transform.position = new Vector3(meadow.x, 0.03f, meadow.z);
            patch.transform.localScale = new Vector3(MeadowHalfSize.x * 2f, 0.05f, MeadowHalfSize.y * 2f);

            Material reedDark = MakeMaterial("MantisReeds", new Color(0.25f, 0.45f, 0.18f));
            Vector3 thicket = new Vector3(26f, 2f, 12f);
            HabitatZone mantisNymph = MakeHabitat(root.transform, "Habitat_MantisNymph_Reeds (placeholder)", SpeciesId.PrayingMantis, LifeStageId.Nymph,
                thicket, new Vector3(16f, 4f, 24f), 0.5f, true);
            var rng = new System.Random(777);
            for (int i = 0; i < 30; i++)
            {
                GameObject stalk = Visual(PrimitiveType.Cylinder, mantisNymph.transform, reedDark, "Reed");
                float h = 2f + (float)rng.NextDouble() * 3f;
                stalk.transform.position = new Vector3(thicket.x + ((float)rng.NextDouble() * 2f - 1f) * 7f, h,
                                                       thicket.z + ((float)rng.NextDouble() * 2f - 1f) * 11f);
                stalk.transform.localScale = new Vector3(0.18f, h, 0.18f);
            }

            var so = new SerializedObject(live);
            SerializedProperty list = so.FindProperty("species");
            list.arraySize = sets.Length;
            for (int i = 0; i < sets.Length; i++)
            {
                SerializedProperty entry = list.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("species").enumValueIndex = (int)sets[i].Species;
                entry.FindPropertyRelative("juvenileBody").objectReferenceValue = sets[i].Juvenile;
                entry.FindPropertyRelative("adultBody").objectReferenceValue = sets[i].Adult;
                entry.FindPropertyRelative("emergenceHeight").floatValue = sets[i].EmergenceHeight;
                SetArray(entry.FindPropertyRelative("adultExtras"), sets[i].AdultExtras);
                SetArray(entry.FindPropertyRelative("juvenileOnly"), sets[i].JuvenileOnly);
                SetArray(entry.FindPropertyRelative("adultOnly"), sets[i].AdultOnly);
                SetArray(entry.FindPropertyRelative("bothStages"), sets[i].BothStages);
            }
            SetArray(so.FindProperty("habitats"), pond, mothLarva, mantisNymph);
            so.ApplyModifiedPropertiesWithoutUndo();
            return live;
        }

        /// <summary>
        /// Where adult NPCs live: dragonflies over the whole marsh, moths over the meadow, mantises in the reed thicket
        /// (the last two are placeholders). The zones sit under LiveMarsh with the juvenile ones.
        /// </summary>
        private static void BuildNpcSpawner(EcosystemDirector director, LiveMarsh live, NpcBug dragonfly, NpcBug moth, NpcBug mantis)
        {
            Transform zones = live.transform;
            Vector3 airSize = new Vector3((HalfWidth - 6f) * 2f, 6f, (HalfLength - 25f) * 2f);
            HabitatZone air = MakeHabitat(zones, "Habitat_DragonflyAdult_MarshAir", SpeciesId.Dragonfly, LifeStageId.Adult,
                new Vector3(0f, 5f, 0f), airSize, 3f, false);
            Vector3 meadowSize = new Vector3(22f, 3f, 30f);
            HabitatZone meadow = MakeHabitat(zones, "Habitat_MothAdult_Meadow", SpeciesId.Moth, LifeStageId.Adult,
                MeadowCentre + Vector3.up * 2.5f, meadowSize, 1.5f, false);
            Vector3 thicketSize = new Vector3(16f, 1f, 24f);
            HabitatZone thicket = MakeHabitat(zones, "Habitat_MantisAdult_Reeds (placeholder)", SpeciesId.PrayingMantis, LifeStageId.Adult,
                new Vector3(26f, 0.9f, 12f), thicketSize, 0f, true);

            var spawner = new GameObject("NpcSpawner").AddComponent<MarshNpcSpawner>();
            var so = new SerializedObject(spawner);
            so.FindProperty("director").objectReferenceValue = director;
            SerializedProperty list = so.FindProperty("habitats");
            list.arraySize = 3;
            SetNpcHabitat(list.GetArrayElementAtIndex(0), SpeciesId.Dragonfly, dragonfly, air, airSize * 0.5f);
            SetNpcHabitat(list.GetArrayElementAtIndex(1), SpeciesId.Moth, moth, meadow, meadowSize * 0.5f);
            SetNpcHabitat(list.GetArrayElementAtIndex(2), SpeciesId.PrayingMantis, mantis, thicket, thicketSize * 0.5f);
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetNpcHabitat(SerializedProperty entry, SpeciesId species, NpcBug prefab, HabitatZone zone, Vector3 halfSize)
        {
            entry.FindPropertyRelative("species").enumValueIndex = (int)species;
            entry.FindPropertyRelative("prefab").objectReferenceValue = prefab;
            entry.FindPropertyRelative("zone").objectReferenceValue = zone;
            entry.FindPropertyRelative("areaHalfSize").vector3Value = halfSize;
        }

        private static HabitatZone MakeHabitat(Transform parent, string name, SpeciesId species, LifeStageId stage,
                                               Vector3 centre, Vector3 size, float startHeight, bool placeholder)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = centre;
            var zone = go.AddComponent<HabitatZone>();
            zone.Configure(species, stage, size, startHeight, placeholder);
            return zone;
        }

        private static void SetArray(SerializedProperty list, params Object[] items)
        {
            list.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        /// <summary>Tall reeds rising out of the birth pond above each underwater reed bed: where an adult emerges.</summary>
        private static void BuildEmergenceReeds(Material reed, Vector3 pondCentre)
        {
            var root = new GameObject("EmergenceReeds").transform;
            var rng = new System.Random(2468);
            for (int bed = 0; bed < NymphTestSceneBuilder.ReedBedOffsets.Length; bed++)
            {
                Vector3 c = NymphTestSceneBuilder.ReedBedOffsets[bed];
                float r = NymphTestSceneBuilder.ReedBedRadii[bed];
                for (int i = 0; i < 7; i++)
                {
                    GameObject stalk = Visual(PrimitiveType.Cylinder, root, reed, "Reed");
                    float h = 2.5f + (float)rng.NextDouble() * 2.5f;
                    float x = pondCentre.x + c.x + ((float)rng.NextDouble() * 2f - 1f) * r * 0.8f;
                    float z = pondCentre.z + c.z + ((float)rng.NextDouble() * 2f - 1f) * r * 0.8f;
                    stalk.transform.position = new Vector3(x, h, z);
                    stalk.transform.localScale = new Vector3(0.15f, h, 0.15f);
                }
            }
        }

        private static void BuildMarsh(Material mud, Material water, Material lilyPad, Material reed)
        {
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "MarshGround";
            ground.transform.localScale = new Vector3(HalfWidth * 0.2f, 1f, HalfLength * 0.2f);
            ground.GetComponent<Renderer>().sharedMaterial = mud;
            // The nymph pond lies under the ground: it must not sit in the ground's shadow.
            ground.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

            // Birth pond at the south end, over the sunken nymph pond.
            MakeWaterDisc("BirthPond", water, new Vector3(0f, 0.02f, BirthPondZ), BirthPondDiameter);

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
            disc.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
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
