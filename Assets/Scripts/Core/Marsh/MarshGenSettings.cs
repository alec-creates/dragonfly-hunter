using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Inspector tuning for the procedural marsh and its terrarium-glass boundary. Data only: the host and every client
    /// must load the same asset (Resources/MarshGenSettings) so one seed gives one marsh. Without the asset the
    /// <see cref="MarshGenTuning"/> defaults are used. Densities are per 1000 m² of playable area.
    /// </summary>
    [CreateAssetMenu(fileName = "MarshGenSettings", menuName = "Dragonfly Hunter/Marsh Generation Settings")]
    public sealed class MarshGenSettings : ScriptableObject
    {
        public const string ResourcePath = "MarshGenSettings";

        [Header("Map")]
        [Tooltip("Width (X) and length (Z) of the whole map inside the glass, in metres. Centred on the world origin.")]
        [SerializeField] private Vector2 mapSize = new Vector2(80f, 220f);
        [Tooltip("Open air kept clear inside the glass, in metres. Nothing is placed in this strip, so there is always room to turn before the wall.")]
        [SerializeField] private float edgeMargin = 6f;

        [Header("Terrain")]
        [SerializeField] private float terrainSampleSpacing = 2f;
        [Tooltip("Largest rise or dip of the rolling ground, in metres.")]
        [SerializeField] private float terrainAmplitude = 1.2f;
        [Tooltip("Rough distance between hummocks, in metres.")]
        [SerializeField] private float terrainNoiseScale = 24f;
        [SerializeField] private float pondDepth = 1.5f;

        [Header("Ponds")]
        [SerializeField] private int pondCountMin = 3;
        [SerializeField] private int pondCountMax = 5;
        [SerializeField] private float pondRadiusMin = 4f;
        [SerializeField] private float pondRadiusMax = 9f;
        [Tooltip("How far the shoreline wobbles, as a fraction of the radius.")]
        [Range(0f, 0.6f)]
        [SerializeField] private float pondIrregularity = 0.25f;
        [SerializeField] private int pondShapePoints = 16;
        [Tooltip("Least dry land between two ponds, in metres.")]
        [SerializeField] private float pondGap = 6f;

        [Header("Density (per 1000 m²)")]
        [SerializeField] private float reedBedDensity = 0.8f;
        [SerializeField] private float reedBedRadiusMin = 1.5f;
        [SerializeField] private float reedBedRadiusMax = 3.5f;
        [SerializeField] private float obstacleDensity = 0.6f;
        [Tooltip("Share of obstacles that are logs; the rest are rocks.")]
        [Range(0f, 1f)]
        [SerializeField] private float logShare = 0.4f;
        [SerializeField] private float flowerPatchDensity = 1.2f;
        [SerializeField] private float leafPatchDensity = 1f;
        [SerializeField] private float foodPatchRadius = 2.5f;
        [SerializeField] private int foodPerPatchMin = 3;
        [SerializeField] private int foodPerPatchMax = 6;

        [Header("Hazards")]
        [Tooltip("Hazard plants per 1000 m², split between the types by the weights below.")]
        [SerializeField] private float hazardFrequency = 1f;
        [SerializeField] private float thornbushWeight = 1f;
        [SerializeField] private float sundewWeight = 1f;
        [SerializeField] private float snapTrapWeight = 0.6f;
        [SerializeField] private float broadFernWeight = 1f;
        [Tooltip("Least distance between two hazard plants, in metres.")]
        [SerializeField] private float hazardSpacing = 6f;

        [Header("Spawns")]
        [SerializeField] private int playerSpawnCount = MarshEcosystemConfig.DefaultPlayerCap;
        [Tooltip("Least distance from a player spawn to any hazard plant or other player spawn, in metres.")]
        [SerializeField] private float spawnSafetyRadius = 12f;
        [SerializeField] private int npcSpawnZoneCount = 6;
        [SerializeField] private float npcSpawnZoneRadius = 6f;

        [Header("Terrarium glass")]
        [Tooltip("The glass starts to show when a bug is this close, in metres.")]
        [SerializeField] private float glassFadeInDistance = 5f;
        [Tooltip("Speed, in metres per second, a bug is pushed back off the glass when it touches it.")]
        [SerializeField] private float glassBounceStrength = 6f;

        public Vector2 MapSize => mapSize;
        public float EdgeMargin => edgeMargin;
        public float GlassFadeInDistance => glassFadeInDistance;
        public float GlassBounceStrength => glassBounceStrength;

        public MarshGenTuning ToTuning() => new MarshGenTuning
        {
            MapSize = mapSize,
            EdgeMargin = edgeMargin,
            TerrainSampleSpacing = terrainSampleSpacing,
            TerrainAmplitude = terrainAmplitude,
            TerrainNoiseScale = terrainNoiseScale,
            PondDepth = pondDepth,
            PondCountMin = pondCountMin,
            PondCountMax = pondCountMax,
            PondRadiusMin = pondRadiusMin,
            PondRadiusMax = pondRadiusMax,
            PondIrregularity = pondIrregularity,
            PondShapePoints = pondShapePoints,
            PondGap = pondGap,
            ReedBedDensity = reedBedDensity,
            ReedBedRadiusMin = reedBedRadiusMin,
            ReedBedRadiusMax = reedBedRadiusMax,
            ObstacleDensity = obstacleDensity,
            LogShare = logShare,
            FlowerPatchDensity = flowerPatchDensity,
            LeafPatchDensity = leafPatchDensity,
            FoodPatchRadius = foodPatchRadius,
            FoodPerPatchMin = foodPerPatchMin,
            FoodPerPatchMax = foodPerPatchMax,
            HazardFrequency = hazardFrequency,
            ThornbushWeight = thornbushWeight,
            SundewWeight = sundewWeight,
            SnapTrapWeight = snapTrapWeight,
            BroadFernWeight = broadFernWeight,
            HazardSpacing = hazardSpacing,
            PlayerSpawnCount = playerSpawnCount,
            SpawnSafetyRadius = spawnSafetyRadius,
            NpcSpawnZoneCount = npcSpawnZoneCount,
            NpcSpawnZoneRadius = npcSpawnZoneRadius,
        };

        public static MarshGenSettings Load() => Resources.Load<MarshGenSettings>(ResourcePath);

        private void OnValidate()
        {
            pondCountMax = Mathf.Max(pondCountMin, pondCountMax);
            pondRadiusMax = Mathf.Max(pondRadiusMin, pondRadiusMax);
            reedBedRadiusMax = Mathf.Max(reedBedRadiusMin, reedBedRadiusMax);
            foodPerPatchMax = Mathf.Max(foodPerPatchMin, foodPerPatchMax);
            glassFadeInDistance = Mathf.Max(0f, glassFadeInDistance);
            glassBounceStrength = Mathf.Max(0f, glassBounceStrength);
        }
    }
}
