using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The numbers <see cref="MarshGenerator"/> works from, as plain C# so tests and tools can build one with
    /// <c>new</c>. <see cref="MarshGenSettings"/> is the Inspector-facing asset that produces one of these. Distances are
    /// metres; densities are "per 1000 m² of playable area". Host and clients must use identical values, or the same seed
    /// gives different marshes.
    /// </summary>
    public sealed class MarshGenTuning
    {
        public Vector2 MapSize { get; set; } = new Vector2(80f, 220f);
        public float EdgeMargin { get; set; } = 6f;

        public float TerrainSampleSpacing { get; set; } = 2f;
        public float TerrainAmplitude { get; set; } = 1.2f;
        public float TerrainNoiseScale { get; set; } = 24f;
        public float PondDepth { get; set; } = 1.5f;

        public int PondCountMin { get; set; } = 3;
        public int PondCountMax { get; set; } = 5;
        public float PondRadiusMin { get; set; } = 4f;
        public float PondRadiusMax { get; set; } = 9f;
        public float PondIrregularity { get; set; } = 0.25f;
        public int PondShapePoints { get; set; } = 16;
        public float PondGap { get; set; } = 6f;

        public float ReedBedDensity { get; set; } = 0.8f;
        public float ReedBedRadiusMin { get; set; } = 1.5f;
        public float ReedBedRadiusMax { get; set; } = 3.5f;

        public float ObstacleDensity { get; set; } = 0.6f;
        public float LogShare { get; set; } = 0.4f;

        public float FlowerPatchDensity { get; set; } = 1.2f;
        public float LeafPatchDensity { get; set; } = 1f;
        public float FoodPatchRadius { get; set; } = 2.5f;
        public int FoodPerPatchMin { get; set; } = 3;
        public int FoodPerPatchMax { get; set; } = 6;

        public float HazardFrequency { get; set; } = 1f;
        public float ThornbushWeight { get; set; } = 1f;
        public float SundewWeight { get; set; } = 1f;
        public float SnapTrapWeight { get; set; } = 0.6f;
        public float BroadFernWeight { get; set; } = 1f;
        public float HazardSpacing { get; set; } = 6f;

        public int SkunkCabbagePerPond { get; set; } = 3;
        public int ArrowheadPerPond { get; set; } = 4;
        public float BroadLeafSizeMin { get; set; } = 0.85f;
        public float BroadLeafSizeMax { get; set; } = 1.25f;

        public int PlayerSpawnCount { get; set; } = MarshEcosystemConfig.DefaultPlayerCap;
        public float SpawnSafetyRadius { get; set; } = 12f;

        public int NpcSpawnZoneCount { get; set; } = 6;
        public float NpcSpawnZoneRadius { get; set; } = 6f;

        public float HazardWeight(HazardLook plant)
        {
            switch (plant)
            {
                case HazardLook.Thornbush: return ThornbushWeight;
                case HazardLook.Sundew: return SundewWeight;
                case HazardLook.SnapTrap: return SnapTrapWeight;
                case HazardLook.BroadFern: return BroadFernWeight;
                default: return 0f;
            }
        }

        /// <summary>A copy with every value pulled into a range the generator can always work with.</summary>
        public MarshGenTuning Sanitized()
        {
            var t = (MarshGenTuning)MemberwiseClone();
            t.MapSize = new Vector2(Mathf.Max(10f, MapSize.x), Mathf.Max(10f, MapSize.y));
            float maxMargin = Mathf.Min(t.MapSize.x, t.MapSize.y) * 0.25f;
            t.EdgeMargin = Mathf.Clamp(EdgeMargin, 0f, maxMargin);

            t.TerrainSampleSpacing = Mathf.Max(0.5f, TerrainSampleSpacing);
            t.TerrainAmplitude = Mathf.Max(0f, TerrainAmplitude);
            t.TerrainNoiseScale = Mathf.Max(1f, TerrainNoiseScale);
            t.PondDepth = Mathf.Max(0f, PondDepth);

            t.PondCountMin = Math.Max(0, PondCountMin);
            t.PondCountMax = Math.Max(t.PondCountMin, PondCountMax);
            t.PondRadiusMin = Mathf.Max(0.5f, PondRadiusMin);
            t.PondRadiusMax = Mathf.Max(t.PondRadiusMin, PondRadiusMax);
            t.PondIrregularity = Mathf.Clamp(PondIrregularity, 0f, 0.6f);
            t.PondShapePoints = Math.Max(6, PondShapePoints);
            t.PondGap = Mathf.Max(0f, PondGap);

            t.ReedBedDensity = Mathf.Max(0f, ReedBedDensity);
            t.ReedBedRadiusMin = Mathf.Max(0.1f, ReedBedRadiusMin);
            t.ReedBedRadiusMax = Mathf.Max(t.ReedBedRadiusMin, ReedBedRadiusMax);
            t.ObstacleDensity = Mathf.Max(0f, ObstacleDensity);
            t.LogShare = Mathf.Clamp01(LogShare);

            t.FlowerPatchDensity = Mathf.Max(0f, FlowerPatchDensity);
            t.LeafPatchDensity = Mathf.Max(0f, LeafPatchDensity);
            t.FoodPatchRadius = Mathf.Max(0.1f, FoodPatchRadius);
            t.FoodPerPatchMin = Math.Max(1, FoodPerPatchMin);
            t.FoodPerPatchMax = Math.Max(t.FoodPerPatchMin, FoodPerPatchMax);

            t.HazardFrequency = Mathf.Max(0f, HazardFrequency);
            t.ThornbushWeight = Mathf.Max(0f, ThornbushWeight);
            t.SundewWeight = Mathf.Max(0f, SundewWeight);
            t.SnapTrapWeight = Mathf.Max(0f, SnapTrapWeight);
            t.BroadFernWeight = Mathf.Max(0f, BroadFernWeight);
            t.HazardSpacing = Mathf.Max(0f, HazardSpacing);

            t.SkunkCabbagePerPond = Math.Max(0, SkunkCabbagePerPond);
            t.ArrowheadPerPond = Math.Max(0, ArrowheadPerPond);
            t.BroadLeafSizeMin = Mathf.Max(0.2f, BroadLeafSizeMin);
            t.BroadLeafSizeMax = Mathf.Max(t.BroadLeafSizeMin, BroadLeafSizeMax);

            t.PlayerSpawnCount = Math.Max(0, PlayerSpawnCount);
            t.SpawnSafetyRadius = Mathf.Max(0f, SpawnSafetyRadius);
            t.NpcSpawnZoneCount = Math.Max(0, NpcSpawnZoneCount);
            t.NpcSpawnZoneRadius = Mathf.Max(0.5f, NpcSpawnZoneRadius);
            return t;
        }
    }
}
