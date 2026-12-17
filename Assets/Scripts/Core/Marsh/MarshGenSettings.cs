using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Inspector tuning for the procedural marsh, its terrarium-glass boundary and the ground outside it, and its ambient
    /// life (lily pads, glow, swarms, ripples, reed sway, sun rays). Data only: the host and every client must load the
    /// same asset (Resources/MarshGenSettings) so one seed gives one marsh. Without the asset the
    /// <see cref="MarshGenTuning"/>, <see cref="MarshAmbientTuning"/> and <see cref="SunRayTuning"/> defaults are used.
    /// Densities are per 1000 m² of playable area.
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

        [Header("Broad-leaf shelter plants")]
        [Tooltip("Skunk cabbages on the damp bank around each pond. Bugs under their leaves are out of the rain.")]
        [SerializeField] private int skunkCabbagePerPond = 3;
        [Tooltip("Arrowheads standing in each pond's shallows. Bugs under their leaves are out of the rain.")]
        [SerializeField] private int arrowheadPerPond = 4;
        [Tooltip("Smallest and largest plant, as a scale on its leaves and the dry space under them.")]
        [SerializeField] private float broadLeafSizeMin = 0.85f;
        [SerializeField] private float broadLeafSizeMax = 1.25f;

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
        [Tooltip("The glass's own faint colour, face on.")]
        [SerializeField] private Color glassTint = new Color(0.80f, 0.92f, 0.95f, 1f);
        [Tooltip("How much of the glass shows face on; grazing angles add a fresnel sheen on top.")]
        [Range(0f, 0.5f)]
        [SerializeField] private float glassOpacity = 0.07f;
        [Tooltip("How much the glass mirrors the sky.")]
        [Range(0f, 1f)]
        [SerializeField] private float glassReflection = 0.6f;
        [Tooltip("How far the tint leans toward the current sky and haze colour, so the pane matches the time of day.")]
        [Range(0f, 1f)]
        [SerializeField] private float glassSkyTint = 0.35f;
        [Tooltip("How fast the soft shimmer bands slide across the glass.")]
        [SerializeField] private float glassShimmerSpeed = 0.4f;
        [Tooltip("Shimmer band size: lower is wider.")]
        [SerializeField] private float glassBandScale = 0.35f;

        [Header("Outer bank (past the glass)")]
        [Tooltip("Metres from the glass over which the ground outside rises into a bank.")]
        [SerializeField] private float outerBankRise = 14f;
        [Tooltip("Height of the bank top outside the glass, in metres.")]
        [SerializeField] private float outerBankHeight = 4.5f;
        [Tooltip("How far the ground outside runs, in metres from the glass. Fog hides its end.")]
        [SerializeField] private float outerBankReach = 600f;
        [SerializeField] private Color outerBankColor = new Color(0.40f, 0.41f, 0.26f);

        [Header("Lily pads")]
        [Tooltip("Share of each pond's open water the pads cover.")]
        [Range(0f, 0.6f)]
        [SerializeField] private float lilyPadCoverage = 0.16f;
        [SerializeField] private float lilyPadSizeMin = 0.45f;
        [SerializeField] private float lilyPadSizeMax = 1.1f;
        [Tooltip("Open water kept between the pads and the shore, in metres.")]
        [SerializeField] private float lilyPadShoreGap = 0.8f;
        [Range(0f, 1f)]
        [SerializeField] private float lilyFlowerChance = 0.15f;
        [Tooltip("Pads at least this wide (radius, metres) shelter a small bug, such as a moth, from the rain.")]
        [SerializeField] private float lilyPadShelterMinSize = 0.85f;
        [Tooltip("How high over a big pad a small bug is still sheltered, in metres.")]
        [SerializeField] private float lilyPadShelterHeight = 0.45f;

        [Header("Ambient life")]
        [Tooltip("Height of firefly swarms above the ground or water, in metres.")]
        [SerializeField] private float fireflyHeight = 1.7f;
        [Tooltip("Height of gnat clouds above the water, in metres.")]
        [SerializeField] private float flySwarmHeight = 1.4f;
        [SerializeField] private int glowClustersPerPond = 2;
        [Tooltip("Average seconds between ripples, across all the ponds together.")]
        [SerializeField] private float rippleInterval = 1.6f;
        [Tooltip("Widest a ripple ring spreads, in metres.")]
        [SerializeField] private float rippleSize = 1.4f;
        [Tooltip("Pollen motes per second drifting in each sunbeam at full strength.")]
        [SerializeField] private float sunMoteRate = 5f;

        [Header("Reeds")]
        [Tooltip("Calm sway at the reed tips, in metres.")]
        [SerializeField] private float reedSwayStrength = 0.18f;
        [SerializeField] private float reedSwaySpeed = 0.8f;
        [Tooltip("Extra sway a slow breeze adds at its peak, in metres.")]
        [SerializeField] private float reedGustStrength = 0.12f;
        [Tooltip("Seconds from one breeze to the next.")]
        [SerializeField] private float reedGustPeriod = 11f;

        [Header("Sun rays")]
        [Tooltip("Beams placed by the biggest reed beds (then rocks).")]
        [SerializeField] private int sunbeamCount = 8;
        [Tooltip("Cloud coverage (MarshSkySettings) at or below which the sky is clear: clouds alone make no beams.")]
        [Range(0f, 1f)]
        [SerializeField] private float sunRayClearSky = 0.15f;
        [Tooltip("Cloud coverage from which thick cloud starts hiding the sun.")]
        [Range(0f, 1f)]
        [SerializeField] private float sunRayOvercast = 0.8f;
        [Tooltip("How much broken cloud alone lights a beam.")]
        [Range(0f, 1f)]
        [SerializeField] private float sunRayCloudWeight = 0.6f;
        [Tooltip("How much reeds, rocks or logs between a beam and the sun light it.")]
        [Range(0f, 1f)]
        [SerializeField] private float sunRayCanopyWeight = 1f;
        [Tooltip("Degrees above the horizon treeline over which a low sun stops streaming through the far trees.")]
        [SerializeField] private float sunRayTreelineMargin = 10f;

        public Vector2 MapSize => mapSize;
        public float EdgeMargin => edgeMargin;
        public float GlassFadeInDistance => glassFadeInDistance;
        public float GlassBounceStrength => glassBounceStrength;
        public Color GlassTint => glassTint;
        public float GlassOpacity => glassOpacity;
        public float GlassReflection => glassReflection;
        public float GlassSkyTint => glassSkyTint;
        public float GlassShimmerSpeed => glassShimmerSpeed;
        public float GlassBandScale => glassBandScale;
        public float OuterBankRise => outerBankRise;
        public float OuterBankHeight => outerBankHeight;
        public float OuterBankReach => outerBankReach;
        public Color OuterBankColor => outerBankColor;
        public float RippleInterval => rippleInterval;
        public float RippleSize => rippleSize;
        public float SunMoteRate => sunMoteRate;
        public float ReedSwayStrength => reedSwayStrength;
        public float ReedSwaySpeed => reedSwaySpeed;
        public float ReedGustStrength => reedGustStrength;
        public float ReedGustPeriod => reedGustPeriod;

        public MarshAmbientTuning ToAmbientTuning() => new MarshAmbientTuning
        {
            LilyPadCoverage = lilyPadCoverage,
            LilyPadSizeMin = lilyPadSizeMin,
            LilyPadSizeMax = lilyPadSizeMax,
            LilyPadShoreGap = lilyPadShoreGap,
            LilyFlowerChance = lilyFlowerChance,
            LilyPadShelterMinSize = lilyPadShelterMinSize,
            LilyPadShelterHeight = lilyPadShelterHeight,
            FireflyHeight = fireflyHeight,
            FlySwarmHeight = flySwarmHeight,
            GlowClustersPerPond = glowClustersPerPond,
            SunbeamCount = sunbeamCount,
        };

        public SunRayTuning ToSunRayTuning() => new SunRayTuning
        {
            ClearSkyCover = sunRayClearSky,
            OvercastCover = sunRayOvercast,
            CloudWeight = sunRayCloudWeight,
            CanopyWeight = sunRayCanopyWeight,
            TreelineMargin = sunRayTreelineMargin,
        };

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
            SkunkCabbagePerPond = skunkCabbagePerPond,
            ArrowheadPerPond = arrowheadPerPond,
            BroadLeafSizeMin = broadLeafSizeMin,
            BroadLeafSizeMax = broadLeafSizeMax,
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
            outerBankRise = Mathf.Max(0.5f, outerBankRise);
            outerBankReach = Mathf.Max(outerBankRise + 1f, outerBankReach);
            lilyPadSizeMax = Mathf.Max(lilyPadSizeMin, lilyPadSizeMax);
            skunkCabbagePerPond = Mathf.Max(0, skunkCabbagePerPond);
            arrowheadPerPond = Mathf.Max(0, arrowheadPerPond);
            broadLeafSizeMax = Mathf.Max(broadLeafSizeMin, broadLeafSizeMax);
            lilyPadShelterHeight = Mathf.Max(0f, lilyPadShelterHeight);
            glowClustersPerPond = Mathf.Max(0, glowClustersPerPond);
            rippleInterval = Mathf.Max(0.05f, rippleInterval);
            rippleSize = Mathf.Max(0.05f, rippleSize);
            sunMoteRate = Mathf.Max(0f, sunMoteRate);
            reedGustPeriod = Mathf.Max(0.5f, reedGustPeriod);
            sunbeamCount = Mathf.Max(0, sunbeamCount);
        }
    }
}
