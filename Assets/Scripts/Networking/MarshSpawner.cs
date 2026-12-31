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
        // Style B: a few faceted log and rock shapes, shared by every log and rock of a marsh.
        private const int PropVariants = 4;
        private const float GroundNormalTilt = 0.16f;
        // Reed bases sink into shade like ambient occlusion inside a clump.
        private const float ReedBaseShade = 0.35f;
        // MothLarvaController keeps to a box this size round its habitat's centre.
        private static readonly Vector2 LarvaReach = new Vector2(10f, 14f);
        private static readonly Vector2 MeadowReach = new Vector2(11f, 15f);
        // Pond smoothness: how tight MarshWater's sun and moon glints are (1 a pin-point, 0 a broad sheen).
        private const float WaterGlint = 0.88f;
        // The scene's hand-made scenery under the "Marsh" root that the generated marsh replaces.
        private static readonly string[] ReplacedScenery = { "Water", "LilyPads", "WaterStriders", "Foliage", "Landmarks" };

        private readonly List<Object> owned = new List<Object>();
        // Palette-coloured copies of the hand-placed scene's grass and reed materials; they outlive marsh rebuilds.
        private readonly Dictionary<Material, Material> sceneFoliage = new Dictionary<Material, Material>();
        private readonly List<Vector2> items = new List<Vector2>();
        private readonly List<Vector2> hotspots = new List<Vector2>();
        private readonly List<Vector3> reedTops = new List<Vector3>();
        // Each habitat's height above the ground, from the hand-made scene, kept when it moves.
        private readonly Dictionary<HabitatZone, float> habitatLift = new Dictionary<HabitatZone, float>();
        private readonly MarshAmbientLife ambient = new MarshAmbientLife();
        private static readonly int SmoothnessId = Shader.PropertyToID("_Smoothness");
        private Material foodStem, foodPetal, foodRarePetal, foodLeaf;
        private MarshGenSettings settings;
        private MarshGenSettings defaultSettings;
        private MarshLook look;
        private MarshPalette palette;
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
        /// <summary>What the apex territory may draw from this marsh's prey. <see cref="MarshTerritory"/> says when it is held.</summary>
        public TerritoryStock Stock { get; private set; }
        /// <summary>The tip of every drawn reed blade, to perch on: reeds have no colliders.</summary>
        public IReadOnlyList<Vector3> ReedTops => reedTops;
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
            palette = MarshPalette.Load();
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
            foreach (Material m in sceneFoliage.Values) if (m != null) Destroy(m);
            sceneFoliage.Clear();
            ambient.Release();
            if (defaultSettings != null) Destroy(defaultSettings);
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => TryBuildFor(scene);

        private void OnSceneUnloaded(Scene scene)
        {
            if (scene != marshScene) return;
            ClearBuilt();
            foreach (Material m in sceneFoliage.Values) if (m != null) Destroy(m);
            sceneFoliage.Clear();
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
            List<MarshDressItem> dressing = MarshDressingPlanner.Plan(Layout, new MarshDressingTuning());
            ambient.ExtraFungus = MarshDressingMeshes.MushroomSpots(dressing);
            ambient.Build(Layout, root, Tunables);
            BuildDressing(dressing);
            BuildHaze();
            PlaceHabitats();
            PlaceGoalPond();
            PlaceHostPlant();

            live.AdjustAdultStart = safeAdultStart;
            Stock = new TerritoryStock(Layout.PlayableBounds);
            MarshNpcSpawner npcs = FindInScene<MarshNpcSpawner>();
            if (npcs != null) npcs.UseSpawnZones(Layout, Stock);
            MarshHotspots.Collect(Layout, hotspots);
            FlySpawner[] flySpawners = FindObjectsByType<FlySpawner>(FindObjectsInactive.Exclude);
            for (int i = 0; i < flySpawners.Length; i++) flySpawners[i].UseHotspots(hotspots, Stock);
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
            reedTops.Clear();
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
                else if (top.name == "NymphPond")
                {
                    NymphPondStyle.Apply(top.transform, FindInScene<MarshDayCycle>(), palette, look);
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
            ambient.Recolor(palette);
            RecolorSceneFoliage(scene);
        }

        /// <summary>
        /// The hand-placed scene still has grass and reeds made with the old bright colours (the habitats' grass, the
        /// mantis reeds, bulrushes and cattails). Swap their materials for palette-coloured copies, so every plant in
        /// the marsh takes its colour from <see cref="MarshPalette"/>.
        /// </summary>
        private void RecolorSceneFoliage(Scene scene)
        {
            foreach (GameObject top in scene.GetRootGameObjects())
            {
                if (root != null && top.transform == root) continue;
                foreach (Renderer renderer in top.GetComponentsInChildren<Renderer>(true))
                {
                    Material[] shared = renderer.sharedMaterials;
                    bool changed = false;
                    for (int i = 0; i < shared.Length; i++)
                    {
                        Material source = shared[i];
                        if (source == null) continue;
                        if (!sceneFoliage.TryGetValue(source, out Material copy))
                        {
                            copy = null;
                            if (SceneFoliageColors(source.name, out MarshPalette.Foliage colors))
                            {
                                copy = new Material(source) { name = source.name + " (palette)" };
                                if (copy.HasProperty("_TipColor")) StyleFoliage(copy, colors, ReedBaseShade, false);
                                else copy.SetColor("_BaseColor", Color.Lerp(colors.baseColor, colors.tipColor, 0.6f));
                            }
                            sceneFoliage[source] = copy;
                        }
                        if (copy == null) continue;
                        shared[i] = copy;
                        changed = true;
                    }
                    if (changed) renderer.sharedMaterials = shared;
                }
            }
        }

        private bool SceneFoliageColors(string materialName, out MarshPalette.Foliage colors)
        {
            switch (materialName)
            {
                case "MarshGrass": colors = palette.marshGrass; return true;
                case "MeadowGrass": colors = palette.meadowGrass; return true;
                case "MantisReeds": colors = palette.mantisReeds; return true;
                case "Bulrush": colors = palette.bulrush; return true;
                case "CattailHead": colors = palette.cattailHead; return true;
                case "ReedGreen": colors = palette.Reed(0); return true;
                case "ReedOlive": colors = palette.Reed(1); return true;
                case "ReedDeep": colors = palette.Reed(2); return true;
                case "ReedStraw": colors = palette.Reed(3); return true;
                default: colors = default; return false;
            }
        }

        private void BuildGround()
        {
            Mesh mesh = Own(MarshMeshes.Terrain(Layout.Terrain, SkirtBottom));
            // Style B: drawn faceted, each face one flat colour; the collider keeps the welded grid.
            Mesh faceted = Own(LowPolyMesh.Facet(Instantiate(mesh), GroundNormalTilt, Layout.Seed, flatUv: true));
            Texture2D paint = Own(MarshMeshes.PaintGround(Layout, PaintPixelsPerMetre, palette));
            Material material = Own(look != null && look.Ground != null ? new Material(look.Ground) : NewLit(new Color(0.36f, 0.45f, 0.22f)));
            material.name = "GeneratedMarshGround";
            material.SetTexture("_BaseMap", paint);
            material.SetColor("_BaseColor", Color.white);
            material.SetTextureScale("_DetailAlbedoMap",
                new Vector2(Layout.Bounds.width / MarshMeshes.GrainTile, Layout.Bounds.height / MarshMeshes.GrainTile));

            material.SetFloat(SmoothnessId, 0.05f);
            GameObject ground = MeshObject("Ground", root, faceted, material);
            ground.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off; // the nymph pond lies under it
            ground.AddComponent<MeshCollider>().sharedMesh = mesh;
            BuildOuterBank();
        }

        /// <summary>The ground outside the glass, joined seamlessly to the marsh's edge and running out under the fog.</summary>
        private void BuildOuterBank()
        {
            MarshGenSettings t = Tunables;
            Mesh mesh = Own(LowPolyMesh.Facet(MarshAmbientMeshes.OuterBank(Layout.Terrain, t.OuterBankRise, t.OuterBankHeight, t.OuterBankReach,
                MarshMeshes.GrainTile), GroundNormalTilt, Layout.Seed + 1));
            Material material = Own(look != null && look.Ground != null ? new Material(look.Ground) : NewLit(palette.outerBank));
            material.name = "GeneratedOuterBank";
            material.SetTexture("_BaseMap", Texture2D.whiteTexture);
            material.SetColor("_BaseColor", palette.outerBank);
            material.SetFloat(SmoothnessId, 0.05f);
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
            Material murky = Own(Recolored(look.Water, palette.water, WaterGlint));
            Material goalMurky = Own(Recolored(look.GoalWater, palette.goalWater, WaterGlint));
            for (int i = 0; i < Layout.Ponds.Count; i++)
            {
                MarshPond pond = Layout.Ponds[i];
                // A hair apart in height, so two surfaces can never flicker.
                float y = MarshLayoutQueries.WaterLevel(Layout, pond) + i * 0.002f;
                GameObject surface = MeshObject(i == goal ? "BetterPondWater" : "Pond", water.transform,
                    Own(WaterGridMesh.Pond(pond, y)),
                    i == goal ? goalMurky : murky);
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
            {
                if (look.Reeds[i] == null) continue;
                materials[i] = Own(new Material(look.Reeds[i]));
                StyleFoliage(materials[i], palette.Reed(i), ReedBaseShade, true);
            }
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
                    Vector3 tip = batch.AddFoldedBlade(foot, height, Mathf.Lerp(0.08f, 0.14f, rng.NextUnitFloat()), rng.NextUnitFloat() * 360f,
                        Mathf.Lerp(0.08f, 0.35f, rng.NextUnitFloat()), rng.NextUnitFloat());
                    // A batch with no material is never drawn, so nothing is there to stand on.
                    if (materials[b % materials.Length] != null) reedTops.Add(tip);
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
            Material bark = Own(Recolored(look != null ? look.Log : null, palette.bark, 0.08f));
            Material stone = Own(Recolored(look != null ? look.Rock : null, palette.rock, 0.12f));
            var logs = new Mesh[PropVariants];
            var rocks = new Mesh[PropVariants];
            for (int v = 0; v < PropVariants; v++)
            {
                logs[v] = Own(LowPolyMesh.Log(unchecked(Layout.Seed * 7 + v)));
                rocks[v] = Own(LowPolyMesh.Rock(unchecked(Layout.Seed * 11 + v)));
            }
            for (int i = 0; i < Layout.Obstacles.Count; i++)
            {
                MarshObstacle o = Layout.Obstacles[i];
                float ground = MarshLayoutQueries.GroundAt(Layout, o.Position);
                if (o.Kind == MarshObstacleKind.Log)
                {
                    float thick = MarshLayoutQueries.LogThickness(o);
                    GameObject log = MeshObject("Log", holder.transform, logs[i % PropVariants], bark);
                    log.transform.SetPositionAndRotation(new Vector3(o.Position.x, ground + MarshLayoutQueries.LogLift(o), o.Position.y),
                        Quaternion.Euler(0f, o.Yaw, 90f));
                    log.transform.localScale = new Vector3(thick, o.Size * 0.5f, thick);
                    var capsule = log.AddComponent<CapsuleCollider>();
                    capsule.center = Vector3.zero;
                    capsule.direction = 1;
                    capsule.radius = LowPolyMesh.LogMeanRadius;
                    capsule.height = 2f;
                }
                else
                {
                    Mesh shape = rocks[i % PropVariants];
                    GameObject rock = MeshObject("Rock", holder.transform, shape, stone);
                    rock.transform.SetPositionAndRotation(new Vector3(o.Position.x, ground + MarshLayoutQueries.RockLift(o), o.Position.y),
                        Quaternion.Euler(0f, o.Yaw, 0f));
                    rock.transform.localScale = new Vector3(o.Size, o.Size * 0.55f, o.Size * 0.8f);
                    var collider = rock.AddComponent<MeshCollider>();
                    collider.sharedMesh = shape;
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
            Material skunk = look != null && look.SkunkCabbage != null ? Own(new Material(look.SkunkCabbage)) : null;
            Material arrow = look != null && look.Arrowhead != null ? Own(new Material(look.Arrowhead)) : null;
            if (skunk != null) StyleFoliage(skunk, palette.skunkCabbage, 0.6f, false);
            if (arrow != null) StyleFoliage(arrow, palette.arrowhead, 0.6f, false);
            MarshLook.MarkBroadLeaf(skunk);
            MarshLook.MarkBroadLeaf(arrow);
            for (int i = 0; i < Layout.ShelterPlants.Count; i++)
            {
                MarshShelterPlant plant = Layout.ShelterPlants[i];
                int variant = (int)plant.Kind * ShelterPlantVariants + (i % ShelterPlantVariants);
                if (meshes[variant] == null)
                    meshes[variant] = Own(ShelterPlantMeshes.Plant(plant.Kind, unchecked(Layout.Seed * 31 + variant)));

                bool arrowhead = plant.Kind == MarshShelterPlantKind.Arrowhead;
                Material material = arrowhead ? arrow : skunk;
                if (material == null) material = Own(NewLit(arrowhead ? palette.arrowhead.tipColor : palette.skunkCabbage.tipColor));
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

        /// <summary>
        /// Style B set dressing (<see cref="MarshDressingPlanner"/>): tall dark reeds and grass round the ponds and beds,
        /// pebbles, twigs, leaf litter and small pads, batched by kind and tile. Looks only: no colliders, nothing a rule
        /// reads, and the layout (and its hash) is untouched. The mushrooms among it glow with the ambient fungus.
        /// </summary>
        private void BuildDressing(List<MarshDressItem> items)
        {
            if (items.Count == 0) return;
            var holder = new GameObject("Dressing").transform;
            holder.SetParent(root, false);
            Material reedSource = look != null && look.Reeds != null && look.Reeds.Length > 0 ? look.Reeds[0] : null;
            Material tall = null, reed = null, grass = null;
            if (reedSource != null)
            {
                tall = Own(new Material(reedSource) { name = "DressingTallReed" });
                StyleFoliage(tall, palette.foregroundReed, 0.2f, true);
                reed = Own(new Material(reedSource) { name = "DressingReed" });
                StyleFoliage(reed, palette.Reed(0), ReedBaseShade, true);
                grass = Own(new Material(reedSource) { name = "DressingGrass" });
                StyleFoliage(grass, palette.marshGrass, 0.45f, true);
            }
            var solids = new Dictionary<int, Material>
            {
                [Solid(MarshDressKind.Pebble, 0)] = Own(Recolored(look != null ? look.Rock : null, palette.pebble, 0.15f)),
                [Solid(MarshDressKind.Pebble, 1)] = Own(Recolored(look != null ? look.Rock : null, palette.pebbleDark, 0.15f)),
                [Solid(MarshDressKind.Twig, 0)] = Own(Recolored(look != null ? look.Log : null, palette.bark, 0.05f)),
                [Solid(MarshDressKind.Twig, 1)] = Own(Recolored(look != null ? look.Log : null, palette.bark * 0.7f, 0.05f)),
                [Solid(MarshDressKind.Leaf, 0)] = Own(Recolored(look != null ? look.Leaf : null, palette.leafLitter, 0.05f)),
                [Solid(MarshDressKind.Leaf, 1)] = Own(Recolored(look != null ? look.Leaf : null, palette.leafLitterDark, 0.05f)),
                [Solid(MarshDressKind.ShorePad, 0)] = Own(Recolored(look != null ? look.Leaf : null, palette.lilyPad, 0.35f)),
                [Solid(MarshDressKind.ShorePad, 1)] = Own(Recolored(look != null ? look.Leaf : null, palette.lilyPadDark, 0.35f)),
            };
            foreach (MarshDressingMeshes.Batch batch in MarshDressingMeshes.Build(items))
            {
                Mesh mesh = Own(batch.Mesh);
                Material material;
                switch (batch.Kind)
                {
                    case MarshDressKind.TallReed: material = tall; break;
                    case MarshDressKind.Reed: material = reed; break;
                    case MarshDressKind.Grass: material = grass; break;
                    default: solids.TryGetValue(Solid(batch.Kind, batch.Shade), out material); break;
                }
                if (material == null) continue;
                GameObject go = MeshObject(mesh.name, holder, mesh, material);
                // Only the reeds are tall enough for their shadows to matter.
                bool shadows = batch.Kind == MarshDressKind.TallReed || batch.Kind == MarshDressKind.Reed;
                go.GetComponent<MeshRenderer>().shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            }
            if (tall != null)
            {
                MarshGenSettings t = Tunables;
                holder.gameObject.AddComponent<ReedBreeze>().Configure(new[] { tall, reed, grass }, t.ReedSwayStrength, t.ReedSwaySpeed,
                    t.ReedGustStrength, t.ReedGustPeriod);
            }
        }

        private static int Solid(MarshDressKind kind, int shade) => (int)kind * 2 + shade;

        /// <summary>Flowers and leaves for every food patch, at the same spots on every machine.</summary>
        private void BuildFood()
        {
            MothLife life = FindInScene<MothLife>();
            MothLarvaController larva = FindInScene<MothLarvaController>();
            int rare = MarshLayoutQueries.RareBloomPatch(Layout);
            foodStem = Own(Recolored(look != null ? look.FlowerStem : null, palette.flowerStem, 0.1f));
            foodPetal = Own(Recolored(look != null ? look.NectarPetal : null, palette.nectarPetal, 0.2f));
            // Style B: the nectar caps glow warm orange as night falls (they would read grey under the moon).
            foodPetal.EnableKeyword("_EMISSION");
            foodPetal.SetColor("_EmissionColor", palette.nectarGlow);
            foodRarePetal = Own(Recolored(look != null ? look.RareBloomPetal : null, palette.rareBloomPetal, 0.3f));
            foodLeaf = Own(Recolored(look != null ? look.Leaf : null, palette.leaf, 0.1f));
            var holder = new GameObject("Food").transform;
            holder.SetParent(root, false);
            holder.gameObject.AddComponent<DuskGlow>().ConfigureShared(FindInScene<MarshDayCycle>(), new[] { foodPetal }, 0f);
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
            float h = MarshLayoutQueries.NectarFlowerHeight(Layout, p, v, rare);
            var go = new GameObject(rare ? "RareBloom" : "NectarFlower");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(p.x, ground + h, p.y);
            GameObject stem = MeshObject("Stem", go.transform, LowPolyMesh.Primitive(PrimitiveType.Cylinder), foodStem);
            stem.transform.localPosition = new Vector3(0f, -h * 0.5f, 0f);
            stem.transform.localScale = new Vector3(0.05f, h * 0.5f, 0.05f);
            GameObject petals = MeshObject("Petals", go.transform, LowPolyMesh.Primitive(PrimitiveType.Sphere), rare ? foodRarePetal : foodPetal);
            petals.transform.localScale = rare ? new Vector3(0.8f, 0.25f, 0.8f) : new Vector3(0.42f, 0.15f, 0.42f);
            go.AddComponent<NectarFlower>().Configure(life, petals, rare);
        }

        private void MakeLeaf(Transform parent, Vector2 p, float ground, float v, MothLarvaController larva, MothLife life)
        {
            var go = new GameObject("Leaf");
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(p.x, ground + LeafHeight, p.y);
            GameObject blade = MeshObject("Blade", go.transform, LowPolyMesh.Primitive(PrimitiveType.Sphere), foodLeaf);
            blade.transform.localScale = new Vector3(0.55f, 0.06f, 0.35f);
            blade.transform.localRotation = Quaternion.Euler(0f, v * 360f, 0f);
            go.AddComponent<LeafFood>().Configure(larva, life, blade);
        }

        /// <summary>
        /// Style B's low haze over this marsh, glowing toward the day cycle's key light, and the colour grade that
        /// follows the same clock (warm gold by day, amber at dusk, blue-green at night, green murk under water).
        /// </summary>
        private void BuildHaze()
        {
            MarshDayCycle cycle = FindInScene<MarshDayCycle>();
            MarshHaze haze = root.gameObject.AddComponent<MarshHaze>();
            haze.Configure(cycle, palette, 0f);
            root.gameObject.AddComponent<MarshColorGrade>().Configure(cycle, haze, palette);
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
            // Style B: the solid cyan marker column becomes a soft shaft of light that fades out over the water.
            Transform beacon = goal.transform.Find("Beacon");
            if (beacon != null) GoalBeaconGlow.Restyle(beacon.gameObject, FindInScene<MarshDayCycle>(), Mathf.Min(pond.Radius * 0.6f, 3.5f));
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

        /// <summary>A copy of <paramref name="source"/> (or a plain lit material) in <paramref name="color"/>.</summary>
        private static Material Recolored(Material source, Color color, float smoothness)
        {
            Material material = source != null ? new Material(source) : NewLit(color);
            material.SetColor("_BaseColor", color);
            if (material.HasProperty(SmoothnessId)) material.SetFloat(SmoothnessId, smoothness);
            return material;
        }

        /// <summary>A WindFoliage copy in style B: palette colours, faceted, shaded toward the base; a folded blade shows both sides.</summary>
        private static void StyleFoliage(Material material, MarshPalette.Foliage colors, float baseShade, bool twoSided)
        {
            material.SetColor("_BaseColor", colors.baseColor);
            material.SetColor("_TipColor", colors.tipColor);
            material.SetFloat("_Facet", 1f);
            material.SetFloat("_BaseShade", baseShade);
            if (twoSided) material.SetFloat("_Cull", (float)CullMode.Off);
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
