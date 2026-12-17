using System;
using System.Collections.Generic;
using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.Nymph;
using Unity.Netcode;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Builds the live marsh from a seed (<see cref="MarshGenerator"/>) whenever a scene with a <see cref="LiveMarsh"/>
    /// loads: the ground with its soil skirt, pond water from each shoreline, reed beds, logs and rocks, the nectar
    /// flowers and larva leaves of every food patch (handed to <see cref="MarshFood"/> for regrowth), the hazard plants
    /// (handed to <see cref="MarshHazards"/>), the broad-leaf shelter plants by the ponds, the NPC spawn zones
    /// (<see cref="MarshNpcSpawner"/>), the player starts
    /// (a new adult appears on one, and the host uses them for a spawn without a position) and the terrarium glass
    /// (<see cref="TerrariumGlassWall"/>) with the bank outside it, and the ambient life (<see cref="MarshAmbientLife"/>:
    /// lily pads, glow, fireflies, gnats, ripples, sunbeams; reeds sway with a <see cref="ReedBreeze"/>). The generated
    /// layout is the single source for all of that: the scene's hand-made water, reeds, landmarks, glow and meadow food
    /// are switched off, its painted floor and far slabs are hidden, and the habitat zones, the better pond and the
    /// moth's host plant move onto the generated marsh.
    /// <para>
    /// Every machine builds its own copy. Offline the seed is the one picked in the marsh panel (a fresh one otherwise).
    /// The host shares its seed and layout hash through a <see cref="MarshSeedSync"/> when its session starts; a client
    /// rebuilds from that seed and warns if its hash differs. Created once at start-up and kept across scenes, like
    /// <see cref="MarshFood"/>. Numbers: Resources/MarshGenSettings; materials: Resources/MarshLook.
    /// </para>
    /// </summary>
    public sealed class MarshSpawner : MonoBehaviour
    {
        /// <summary>A new adult appears this far above the ground at a player start.</summary>
        public const float AdultStartHeight = 3f;

        // The scene's painted floor drops this far, under the generated ground, and is hidden: its collider stays as a
        // floor of last resort, and the generated outer bank takes over the view past the glass.
        private const float OldGroundDrop = 2.5f;
        private const float SkirtBottom = -3f;
        private const float PaintPixelsPerMetre = 2f;
        private const float LeafHeight = 0.08f;
        private const float HostPlantHeight = 1.2f;
        private const float ZoneMargin = 1f;
        private const int ShelterPlantVariants = 4;
        // MothLarvaController keeps to a box this size round its habitat's centre.
        private static readonly Vector2 LarvaReach = new Vector2(10f, 14f);
        private static readonly Vector2 MeadowReach = new Vector2(11f, 15f);
        // The scene's hand-made scenery under the "Marsh" root that the generated marsh replaces.
        private static readonly string[] ReplacedScenery = { "Water", "LilyPads", "WaterStriders", "Foliage", "Landmarks" };

        private readonly List<Object> owned = new List<Object>();
        private readonly List<Vector2> items = new List<Vector2>();
        private readonly Dictionary<PrimitiveType, Mesh> primitives = new Dictionary<PrimitiveType, Mesh>();
        // Each habitat's height above the ground, from the hand-made scene, kept when it moves.
        private readonly Dictionary<HabitatZone, float> habitatLift = new Dictionary<HabitatZone, float>();
        private readonly MarshAmbientLife ambient = new MarshAmbientLife();
        private MarshGenSettings settings;
        private MarshGenSettings defaultSettings;
        private MarshLook look;
        private Scene marshScene;
        private LiveMarsh live;
        private Transform root;
        private Func<Vector3, Vector3, Vector3> safeAdultStart;
        private ulong layoutHash;
        private bool hasChosenSeed;
        private int chosenSeed;
        private bool hazardsPlanted;
        private bool foodScanned;
        private bool juvenileStarted;
        private MarshSeedSync sync;
        private bool warnedNoSyncPrefab;

        /// <summary>The marsh being played, or null outside a live marsh scene.</summary>
        public MarshLayout Layout { get; private set; }
        public int Seed => Layout != null ? Layout.Seed : chosenSeed;
        /// <summary>The seed as the 7-character code players share.</summary>
        public string SeedCode => MarshSeed.ToCode(Seed);
        /// <summary>True when the marsh panel may change the seed: a marsh is up and no session runs (clients take the host's).</summary>
        public bool CanChooseSeed => Layout != null && !NetSession.IsActive;
        /// <summary>True when this client's marsh came out differently from the host's, from the same seed.</summary>
        public bool HostHashMismatch { get; private set; }
        /// <summary>The lily pads, glow, swarms and sunbeam spots of the marsh being played, or null.</summary>
        public MarshAmbientLayout Ambient => ambient.Layout;

        // The look and ambient numbers, from the asset or its defaults (the generator handles a missing asset itself).
        private MarshGenSettings Tunables =>
            settings != null ? settings : defaultSettings != null ? defaultSettings : defaultSettings = ScriptableObject.CreateInstance<MarshGenSettings>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("MarshSpawner");
            DontDestroyOnLoad(go);
            go.AddComponent<MarshSpawner>();
        }

        private void Awake()
        {
            settings = MarshGenSettings.Load();
            look = MarshLook.Load();
            safeAdultStart = (juvenileAt, wanted) =>
                Layout != null ? MarshLayoutQueries.SafeAdultStart(Layout, juvenileAt, wanted, AdultStartHeight) : wanted;
            SceneManager.sceneLoaded += OnSceneLoaded;
            SceneManager.sceneUnloaded += OnSceneUnloaded;
            TryBuildFor(SceneManager.GetActiveScene());
        }

        private void OnDestroy()
        {
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneUnloaded -= OnSceneUnloaded;
            ClearBuilt();
            ambient.Release();
            foreach (Mesh mesh in primitives.Values) Destroy(mesh);
            if (defaultSettings != null) Destroy(defaultSettings);
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => TryBuildFor(scene);

        private void OnSceneUnloaded(Scene scene)
        {
            if (scene != marshScene) return;
            ClearBuilt();
            ambient.Release();
            Layout = null;
            live = null;
            habitatLift.Clear();
        }

        // ---------- Seeds ----------

        /// <summary>The marsh panel picked a seed: rebuild now when that is allowed, and use it for the next marsh anyway.</summary>
        public void UseSeed(int seed)
        {
            hasChosenSeed = true;
            chosenSeed = seed;
            if (CanChooseSeed && seed != Layout.Seed) Build(seed);
        }

        /// <summary>Client: the host's seed arrived. Build that marsh, then check it came out the same.</summary>
        public void ApplyHostSeed(int seed, ulong hostHash)
        {
            if (live == null) return;
            if (Layout == null || seed != Layout.Seed) Build(seed);
            HostHashMismatch = hostHash != 0UL && hostHash != layoutHash;
            if (HostHashMismatch)
                Debug.LogWarning($"Dragonfly Hunter: marsh {MarshSeed.ToCode(seed)} came out differently here (layout hash {layoutHash:X16}, " +
                                 $"host {hostHash:X16}). Check both use the same MarshGenSettings and game version.");
        }

        // ---------- Every frame ----------

        private void Update()
        {
            if (Layout == null) return;
            if (!hazardsPlanted)
            {
                MarshHazards hazards = FindAnyObjectByType<MarshHazards>();
                if (hazards != null)
                {
                    hazards.Plant(Layout, marshScene);
                    hazardsPlanted = true;
                }
            }
            if (!foodScanned)
            {
                MarshFood food = FindAnyObjectByType<MarshFood>();
                if (food != null)
                {
                    food.Rescan();
                    foodScanned = true;
                }
            }
            ShareSeed();
        }

        /// <summary>Host: puts this marsh's seed and hash in the session once, for every client present and to come.</summary>
        private void ShareSeed()
        {
            if (NetSession.Role != WorldRole.Authority || (sync != null && sync.IsSpawned)) return;
            GameObject prefab = FindSyncPrefab();
            if (prefab == null)
            {
                if (!warnedNoSyncPrefab)
                    Debug.LogWarning("Dragonfly Hunter: no MarshSeedSync network prefab, so clients cannot build the host's marsh. " +
                                     "Run Dragonfly Hunter > Build Marsh Generation Assets.");
                warnedNoSyncPrefab = true;
                return;
            }
            GameObject instance = Instantiate(prefab);
            sync = instance.GetComponent<MarshSeedSync>();
            sync.Set(Layout.Seed, layoutHash);
            NetSession.SpawnIfAuthority(instance);
        }

        private static GameObject FindSyncPrefab()
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || manager.NetworkConfig?.Prefabs == null) return null;
            foreach (NetworkPrefab entry in manager.NetworkConfig.Prefabs.Prefabs)
            {
                if (entry?.Prefab != null && entry.Prefab.TryGetComponent(out MarshSeedSync _)) return entry.Prefab;
            }
            return null;
        }

        // ---------- Building ----------

        private void TryBuildFor(Scene scene)
        {
            if (!scene.IsValid() || !scene.isLoaded) return;
            LiveMarsh found = null;
            foreach (GameObject top in scene.GetRootGameObjects())
            {
                found = top.GetComponentInChildren<LiveMarsh>(true);
                if (found != null) break;
            }
            if (found == null) return;

            ClearBuilt();
            marshScene = scene;
            live = found;
            juvenileStarted = false;
            AdaptScene(scene);
            Build(hasChosenSeed ? chosenSeed : MarshSeed.NewSeed());
        }

        private void Build(int seed)
        {
            ClearBuilt();
            Layout = MarshGenerator.Generate(seed, settings);
            layoutHash = Layout.ComputeHash();
            HostHashMismatch = false;
            var holder = new GameObject("GeneratedMarsh");
            SceneManager.MoveGameObjectToScene(holder, marshScene);
            root = holder.transform;

            BuildGround();
            BuildPonds();
            BuildReeds();
            BuildObstacles();
            BuildShelterPlants();
            BuildFood();
            BuildGlass();
            ambient.Build(Layout, root, Tunables);
            PlaceHabitats();
            PlaceGoalPond();
            PlaceHostPlant();

            live.AdjustAdultStart = safeAdultStart;
            MarshNpcSpawner npcs = FindInScene<MarshNpcSpawner>();
            if (npcs != null) npcs.UseSpawnZones(Layout);
            RestartLarva();
            hazardsPlanted = false;
            foodScanned = false;
            Debug.Log($"Dragonfly Hunter: marsh {SeedCode}: {Layout.Ponds.Count} ponds, {Layout.Hazards.Count} hazard plants, " +
                      $"{Layout.ShelterPlants.Count} shelter plants, {Layout.FoodPatches.Count} food patches.");
        }

        /// <summary>Takes away the last build. Immediate, so a rescan right after finds only the new food.</summary>
        private void ClearBuilt()
        {
            if (root != null) DestroyImmediate(root.gameObject);
            root = null;
            ambient.Clear();
            for (int i = 0; i < owned.Count; i++)
                if (owned[i] != null) Destroy(owned[i]);
            owned.Clear();
        }

        /// <summary>Switches off the hand-made scenery the generated marsh replaces. Once per scene load.</summary>
        private void AdaptScene(Scene scene)
        {
            habitatLift.Clear();
            foreach (GameObject top in scene.GetRootGameObjects())
            {
                if (top.name == "Marsh")
                {
                    foreach (string name in ReplacedScenery)
                    {
                        Transform part = top.transform.Find(name);
                        if (part != null) part.gameObject.SetActive(false);
                    }
                    // The old floor's banks sat outside the glass and showed thin lines of light where they met the
                    // generated ground; the outer bank replaces both them and the far slabs beyond.
                    Transform floor = top.transform.Find("Terrain/MarshGround");
                    if (floor != null)
                    {
                        floor.position += Vector3.down * OldGroundDrop;
                        if (floor.TryGetComponent(out Renderer floorRenderer)) floorRenderer.enabled = false;
                    }
                    Transform far = top.transform.Find("Terrain/FarGround");
                    if (far != null) far.gameObject.SetActive(false);
                }
                else if (top.name == "Meadow")
                {
                    // Generated food patches are the only food now; the host plant stays and moves.
                    foreach (NectarFlower flower in top.GetComponentsInChildren<NectarFlower>(true)) DestroyImmediate(flower.gameObject);
                    foreach (LeafFood leaf in top.GetComponentsInChildren<LeafFood>(true)) DestroyImmediate(leaf.gameObject);
                    foreach (Transform child in top.transform)
                        if (child.name == "GrassStem") child.gameObject.SetActive(false);
                }
            }

            foreach (HabitatZone zone in live.GetComponentsInChildren<HabitatZone>(true))
                habitatLift[zone] = zone.transform.position.y;
            ambient.Adapt(scene);
        }

        private void BuildGround()
        {
            Mesh mesh = Own(MarshMeshes.Terrain(Layout.Terrain, SkirtBottom));
            Texture2D paint = Own(MarshMeshes.PaintGround(Layout, PaintPixelsPerMetre));
            Material material = Own(look != null && look.Ground != null ? new Material(look.Ground) : NewLit(new Color(0.36f, 0.45f, 0.22f)));
            material.name = "GeneratedMarshGround";
            material.SetTexture("_BaseMap", paint);
            material.SetColor("_BaseColor", Color.white);
            material.SetTextureScale("_DetailAlbedoMap",
                new Vector2(Layout.Bounds.width / MarshMeshes.GrainTile, Layout.Bounds.height / MarshMeshes.GrainTile));

            GameObject ground = MeshObject("Ground", root, mesh, material);
            ground.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off; // the nymph pond lies under it
            ground.AddComponent<MeshCollider>().sharedMesh = mesh;
            BuildOuterBank();
        }

        /// <summary>The ground outside the glass, joined seamlessly to the marsh's edge and running out under the fog.</summary>
        private void BuildOuterBank()
        {
            MarshGenSettings t = Tunables;
            Mesh mesh = Own(MarshAmbientMeshes.OuterBank(Layout.Terrain, t.OuterBankRise, t.OuterBankHeight, t.OuterBankReach,
                MarshMeshes.GrainTile));
            Material material = Own(look != null && look.Ground != null ? new Material(look.Ground) : NewLit(t.OuterBankColor));
            material.name = "GeneratedOuterBank";
            material.SetTexture("_BaseMap", Texture2D.whiteTexture);
            material.SetColor("_BaseColor", t.OuterBankColor);
            // UVs are already in grain tiles.
            material.SetTextureScale("_BaseMap", Vector2.one);
            material.SetTextureScale("_DetailAlbedoMap", Vector2.one);
            GameObject bank = MeshObject("OuterBank", root, mesh, material);
            var renderer = bank.GetComponent<MeshRenderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
        }

        private void BuildPonds()
        {
            if (look == null || look.Water == null) return;
            int goal = MarshLayoutQueries.GoalPondIndex(Layout);
            var water = new GameObject("Water");
            water.SetActive(false); // WaterSurface takes its renderers on Awake
            water.transform.SetParent(root, false);
            var surfaces = new Renderer[Layout.Ponds.Count];
            for (int i = 0; i < Layout.Ponds.Count; i++)
            {
                MarshPond pond = Layout.Ponds[i];
                // A hair apart in height, so two surfaces can never flicker.
                float y = MarshLayoutQueries.WaterLevel(Layout, pond) + i * 0.002f;
                GameObject surface = MeshObject(i == goal ? "BetterPondWater" : "Pond", water.transform,
                    Own(MarshMeshes.Pond(pond, y)), i == goal ? look.GoalWater : look.Water);
                var renderer = surface.GetComponent<MeshRenderer>();
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                surfaces[i] = renderer;
            }
            water.AddComponent<WaterSurface>().Configure(surfaces);
            water.SetActive(true);
        }

        private void BuildReeds()
        {
            if (look == null || look.Reeds == null || look.Reeds.Length == 0) return;
            // Copies, so the breeze can sway this marsh's reeds without touching the material assets.
            var materials = new Material[look.Reeds.Length];
            for (int i = 0; i < materials.Length; i++)
                if (look.Reeds[i] != null) materials[i] = Own(new Material(look.Reeds[i]));
            var batches = new MarshMeshes.ReedBatch[materials.Length];
            for (int i = 0; i < batches.Length; i++) batches[i] = new MarshMeshes.ReedBatch();
            var rng = new SeededNpcRandom(unchecked(Layout.Seed * 13 + 3));

            for (int b = 0; b < Layout.ReedBeds.Count; b++)
            {
                MarshReedBed bed = Layout.ReedBeds[b];
                MarshMeshes.ReedBatch batch = batches[b % batches.Length];
                int blades = Mathf.RoundToInt(bed.Radius * bed.Radius * 5f) + 6;
                for (int k = 0; k < blades; k++)
                {
                    float r = bed.Radius * Mathf.Sqrt(rng.NextUnitFloat());
                    float a = rng.NextUnitFloat() * Mathf.PI * 2f;
                    var p = new Vector2(bed.Center.x + Mathf.Cos(a) * r, bed.Center.y + Mathf.Sin(a) * r);
                    // Taller in the middle of a clump.
                    float middle = 1f - r / Mathf.Max(0.01f, bed.Radius);
                    float height = Mathf.Lerp(1.1f, 1.7f, rng.NextUnitFloat()) + middle * 1.1f;
                    var foot = new Vector3(p.x, MarshLayoutQueries.GroundAt(Layout, p) - 0.05f, p.y);
                    batch.AddBlade(foot, height, Mathf.Lerp(0.06f, 0.11f, rng.NextUnitFloat()), rng.NextUnitFloat() * 360f,
                        Mathf.Lerp(0.08f, 0.35f, rng.NextUnitFloat()), rng.NextUnitFloat());
                }
            }

            var reeds = new GameObject("Reeds").transform;
            reeds.SetParent(root, false);
            for (int i = 0; i < batches.Length; i++)
            {
                if (batches[i].BladeCount == 0 || materials[i] == null) continue;
                MeshObject("Reeds_" + materials[i].name, reeds, Own(batches[i].ToMesh("GeneratedReeds")), materials[i]);
            }
            MarshGenSettings t = Tunables;
            reeds.gameObject.AddComponent<ReedBreeze>().Configure(materials, t.ReedSwayStrength, t.ReedSwaySpeed, t.ReedGustStrength, t.ReedGustPeriod);
        }

        private void BuildObstacles()
        {
            var holder = new GameObject("LogsAndRocks");
            holder.transform.SetParent(root, false);
            Material bark = look != null ? look.Log : null;
            Material stone = look != null ? look.Rock : null;
            for (int i = 0; i < Layout.Obstacles.Count; i++)
            {
                MarshObstacle o = Layout.Obstacles[i];
                float ground = MarshLayoutQueries.GroundAt(Layout, o.Position);
                if (o.Kind == MarshObstacleKind.Log)
                {
                    float thick = MarshLayoutQueries.LogThickness(o);
                    GameObject log = MeshObject("Log", holder.transform, Primitive(PrimitiveType.Cylinder), bark);
                    log.transform.SetPositionAndRotation(new Vector3(o.Position.x, ground + MarshLayoutQueries.LogLift(o), o.Position.y),
                        Quaternion.Euler(0f, o.Yaw, 90f));
                    log.transform.localScale = new Vector3(thick, o.Size * 0.5f, thick);
                    log.AddComponent<CapsuleCollider>();
                }
                else
                {
                    GameObject rock = MeshObject("Rock", holder.transform, Primitive(PrimitiveType.Sphere), stone);
                    rock.transform.SetPositionAndRotation(new Vector3(o.Position.x, ground + MarshLayoutQueries.RockLift(o), o.Position.y),
                        Quaternion.Euler(0f, o.Yaw, 0f));
                    rock.transform.localScale = new Vector3(o.Size, o.Size * 0.55f, o.Size * 0.8f);
                    var collider = rock.AddComponent<MeshCollider>();
                    collider.sharedMesh = Primitive(PrimitiveType.Sphere);
                    collider.convex = true;
                }
            }
        }

        /// <summary>
        /// Skunk cabbage on the banks and arrowhead in the shallows, each with a <see cref="ShelterMarker"/> under its
        /// leaves so rain does not slow a bug beneath. A few mesh variants per kind are shared by every plant.
        /// </summary>
        private void BuildShelterPlants()
        {
            if (Layout.ShelterPlants.Count == 0) return;
            var holder = new GameObject("ShelterPlants");
            holder.transform.SetParent(root, false);
            var meshes = new Mesh[2 * ShelterPlantVariants];
            for (int i = 0; i < Layout.ShelterPlants.Count; i++)
            {
                MarshShelterPlant plant = Layout.ShelterPlants[i];
                int variant = (int)plant.Kind * ShelterPlantVariants + (i % ShelterPlantVariants);
                if (meshes[variant] == null)
                    meshes[variant] = Own(ShelterPlantMeshes.Plant(plant.Kind, unchecked(Layout.Seed * 31 + variant)));

                bool arrowhead = plant.Kind == MarshShelterPlantKind.Arrowhead;
                Material material = look != null ? (arrowhead ? look.Arrowhead : look.SkunkCabbage) : null;
                if (material == null) material = Own(NewLit(arrowhead ? new Color(0.3f, 0.5f, 0.22f) : new Color(0.34f, 0.5f, 0.22f)));
                float baseHeight = MarshShelters.BaseHeight(Layout, plant);
                GameObject go = MeshObject(arrowhead ? "Arrowhead" : "SkunkCabbage", holder.transform, meshes[variant], material);
                go.transform.SetPositionAndRotation(new Vector3(plant.Position.x, baseHeight, plant.Position.y),
                    Quaternion.Euler(0f, plant.Yaw, 0f));
                go.transform.localScale = Vector3.one * plant.Size;

                ShelterZone zone = MarshShelters.ForPlant(plant, baseHeight);
                var marker = new GameObject("Shelter");
                marker.transform.SetParent(holder.transform, false);
                marker.transform.position = new Vector3(zone.Centre.x, zone.Top, zone.Centre.y);
                marker.AddComponent<ShelterMarker>().Configure(zone.Radius, zone.Top - zone.Bottom);
            }
        }

        /// <summary>Flowers and leaves for every food patch, at the same spots on every machine.</summary>
        private void BuildFood()
        {
            MothLife life = FindInScene<MothLife>();
            MothLarvaController larva = FindInScene<MothLarvaController>();
            int rare = MarshLayoutQueries.RareBloomPatch(Layout);
            var holder = new GameObject("Food").transform;
            holder.SetParent(root, false);
            for (int i = 0; i < Layout.FoodPatches.Count; i++)
            {
                MarshFoodPatch patch = Layout.FoodPatches[i];
                MarshLayoutQueries.FoodItems(Layout, i, items);
                for (int k = 0; k < items.Count; k++)
                {
                    Vector2 p = items[k];
                    float ground = MarshLayoutQueries.GroundAt(Layout, p);
                    float v = MarshLayoutQueries.ItemVariation(Layout, i, k);
                    if (patch.Kind == FoodKind.Nectar) MakeFlower(holder, p, ground, v, i == rare && k == 0, life);
                    else MakeLeaf(holder, p, ground, v, larva, life);
                }
            }
        }

        private void MakeFlower(Transform parent, Vector2 p, float ground, float v, bool rare, MothLife life)
        {
            float h = rare ? 0.8f + v * 0.6f : 0.8f + v * 1.6f;
            var go = new GameObject(rare ? "RareBloom" : "NectarFlower");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(p.x, ground + h, p.y);
            GameObject stem = MeshObject("Stem", go.transform, Primitive(PrimitiveType.Cylinder), look != null ? look.FlowerStem : null);
            stem.transform.localPosition = new Vector3(0f, -h * 0.5f, 0f);
            stem.transform.localScale = new Vector3(0.05f, h * 0.5f, 0.05f);
            GameObject petals = MeshObject("Petals", go.transform, Primitive(PrimitiveType.Sphere),
                look != null ? (rare ? look.RareBloomPetal : look.NectarPetal) : null);
            petals.transform.localScale = rare ? new Vector3(0.8f, 0.25f, 0.8f) : new Vector3(0.55f, 0.18f, 0.55f);
            go.AddComponent<NectarFlower>().Configure(life, petals, rare);
        }

        private void MakeLeaf(Transform parent, Vector2 p, float ground, float v, MothLarvaController larva, MothLife life)
        {
            var go = new GameObject("Leaf");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(p.x, ground + LeafHeight, p.y);
            GameObject blade = MeshObject("Blade", go.transform, Primitive(PrimitiveType.Sphere), look != null ? look.Leaf : null);
            blade.transform.localScale = new Vector3(0.55f, 0.06f, 0.35f);
            blade.transform.localRotation = Quaternion.Euler(0f, v * 360f, 0f);
            go.AddComponent<LeafFood>().Configure(larva, life, blade);
        }

        private void BuildGlass()
        {
            var go = new GameObject("Terrarium");
            go.transform.SetParent(root, false);
            go.AddComponent<TerrariumGlassWall>().Configure(Layout.Bounds, Tunables, look != null ? look.Glass : null);
        }

        // ---------- Moving the scene's own pieces onto the generated marsh ----------

        /// <summary>
        /// The moth larva's grass goes to the richest leaf patch, the moth meadow to the richest nectar patch, and the
        /// mantis reeds to the widest reed bed. The dragonfly zones stay: the nymph pond is under the ground, and the
        /// adults' air spans the whole marsh.
        /// </summary>
        private void PlaceHabitats()
        {
            foreach (KeyValuePair<HabitatZone, float> entry in habitatLift)
            {
                HabitatZone zone = entry.Key;
                if (zone == null) continue;
                if (zone.Species == SpeciesId.Moth && zone.Stage == LifeStageId.Larva)
                    MoveToPatch(zone, FoodKind.Leaf, LarvaReach, new Vector2(6f, 6f));
                else if (zone.Species == SpeciesId.Moth && zone.Stage == LifeStageId.Adult)
                    MoveToPatch(zone, FoodKind.Nectar, MeadowReach, new Vector2(zone.Size.x, zone.Size.z));
                else if (zone.Species == SpeciesId.PrayingMantis)
                    MoveToReeds(zone);
            }
        }

        private void MoveToPatch(HabitatZone zone, FoodKind kind, Vector2 reach, Vector2 size)
        {
            int index = MarshLayoutQueries.RichestPatch(Layout, kind, reach);
            if (index < 0) return;
            Vector2 c = Layout.FoodPatches[index].Center;
            Place(zone, c, new Vector3(size.x, zone.Size.y, size.y));
        }

        private void MoveToReeds(HabitatZone zone)
        {
            int index = MarshLayoutQueries.LargestReedBed(Layout);
            if (index < 0) return;
            MarshReedBed bed = Layout.ReedBeds[index];
            float across = bed.Radius * 2f + ZoneMargin * 2f;
            Place(zone, bed.Center, new Vector3(across, zone.Size.y, across));
        }

        private void Place(HabitatZone zone, Vector2 centre, Vector3 size)
        {
            float lift = habitatLift.TryGetValue(zone, out float y) ? y : zone.transform.position.y;
            zone.transform.position = new Vector3(centre.x, MarshLayoutQueries.GroundAt(Layout, centre) + lift, centre.y);
            zone.Configure(zone.Species, zone.Stage, size, zone.SpawnHeight, zone.IsPlaceholder);
        }

        /// <summary>The better pond's egg-laying trigger and beacon go to the pond furthest north.</summary>
        private void PlaceGoalPond()
        {
            int index = MarshLayoutQueries.GoalPondIndex(Layout);
            GoalPond goal = FindInScene<GoalPond>();
            if (index < 0 || goal == null) return;
            MarshPond pond = Layout.Ponds[index];
            goal.transform.position = new Vector3(pond.Center.x, MarshLayoutQueries.WaterLevel(Layout, pond), pond.Center.y);
            if (goal.TryGetComponent(out BoxCollider trigger))
            {
                float across = pond.OuterRadius * 2f + 4f;
                trigger.size = new Vector3(across, trigger.size.y, across);
            }
        }

        /// <summary>The moth's host plant stands just outside its larva's leaf patch, on the side toward the marsh centre.</summary>
        private void PlaceHostPlant()
        {
            HostPlant host = FindInScene<HostPlant>();
            int index = MarshLayoutQueries.RichestPatch(Layout, FoodKind.Leaf, LarvaReach);
            if (host == null || index < 0) return;
            MarshFoodPatch patch = Layout.FoodPatches[index];
            Vector2 toCentre = -patch.Center;
            Vector2 dir = toCentre.sqrMagnitude > 0.01f ? toCentre.normalized : Vector2.up;
            Vector2 p = patch.Center + dir * (patch.Radius + 2f);
            host.transform.position = new Vector3(p.x, MarshLayoutQueries.GroundAt(Layout, p) + HostPlantHeight, p.y);
        }

        /// <summary>
        /// After a rebuild, a juvenile already out in the marsh (a moth larva in its grass, a mantis nymph in its reeds)
        /// starts again in its moved habitat. The dragonfly nymph's pond does not move. The very first build happens
        /// before the live marsh starts its first life, which places it anyway.
        /// </summary>
        private void RestartLarva()
        {
            if (!juvenileStarted)
            {
                juvenileStarted = true;
                return;
            }
            SpeciesId species = live.CurrentSpecies;
            if (live.IsAdult || species == SpeciesId.Dragonfly || !SpeciesCatalog.TryGetFirstStage(species, out LifeStageId stage)) return;
            GameObject body = live.ActiveJuvenileBody;
            HabitatZone zone = live.FindHabitat(species, stage);
            if (body == null || zone == null || !body.TryGetComponent(out ILifeBody juvenile)) return;
            juvenile.BeginLife(zone.RandomStartPoint(ZoneMargin), body.transform.rotation);
        }

        // ---------- Helpers ----------

        private T FindInScene<T>() where T : Component
        {
            foreach (GameObject top in marshScene.GetRootGameObjects())
            {
                T found = top.GetComponentInChildren<T>(true);
                if (found != null) return found;
            }
            return null;
        }

        private T Own<T>(T thing) where T : Object
        {
            owned.Add(thing);
            return thing;
        }

        internal static GameObject MeshObject(string name, Transform parent, Mesh mesh, Material material)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            return go;
        }

        /// <summary>Unity's built-in primitive meshes, borrowed once from a throwaway primitive.</summary>
        private Mesh Primitive(PrimitiveType type)
        {
            if (primitives.TryGetValue(type, out Mesh mesh)) return mesh;
            GameObject temp = GameObject.CreatePrimitive(type);
            mesh = Instantiate(temp.GetComponent<MeshFilter>().sharedMesh);
            DestroyImmediate(temp);
            primitives[type] = mesh;
            return mesh;
        }

        private static Material NewLit(Color color)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            var material = new Material(shader);
            material.SetColor("_BaseColor", color);
            return material;
        }
    }
}
