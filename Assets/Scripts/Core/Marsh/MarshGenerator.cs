using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Builds a <see cref="MarshLayout"/> from a seed. Deterministic: it never touches <c>UnityEngine.Random</c> or
    /// <see cref="System.Random"/>, only <see cref="SeededNpcRandom"/> streams, so the host can share the seed alone and
    /// every machine builds the same marsh. Each kind of element draws from its own stream, so changing, say, the reed
    /// density does not reshuffle the ponds.
    /// <para>
    /// Order matters for fairness: ponds first, then player spawns on dry land, then scenery, food and hazards that must
    /// keep clear of those spawns. Placement is rejection sampling with a fixed attempt budget, so a crowded settings
    /// asset gets fewer items rather than a broken map.
    /// </para>
    /// </summary>
    public static class MarshGenerator
    {
        private const int PlacementAttempts = 60;
        private const int BestCandidateSamples = 24;

        // Dry land kept between a shoreline and a player spawn or NPC zone centre.
        private const float ShoreClearance = 2f;
        // Reeds, logs and rocks keep this far off a player spawn point, so nobody starts inside scenery.
        private const float SpawnClearance = 2f;
        private const float ObstacleGap = 1f;
        private const float HazardReach = 1.5f;
        private const float PondBankWidth = 3f;
        private const float ReedsOnShoreShare = 0.75f;
        private const float LogLengthMin = 3f;
        private const float LogLengthMax = 7f;
        private const float RockSizeMin = 1f;
        private const float RockSizeMax = 3f;
        // Skunk cabbage grows on the damp bank this far outside the shoreline; arrowhead this far inside it, in the shallows.
        private const float BankReachMin = 0.4f;
        private const float BankReachMax = 2f;
        private const float ShallowsMin = 0.3f;
        private const float ShallowsMax = 1.2f;
        // Two shelter plants may tuck their leaves together this much, as a share of their summed reach.
        private const float ShelterPlantOverlap = 0.75f;

        private static readonly HazardLook[] Plants =
        {
            HazardLook.Thornbush, HazardLook.Sundew, HazardLook.SnapTrap, HazardLook.BroadFern,
        };

        private enum Stream
        {
            Terrain = 1,
            Ponds = 2,
            Players = 3,
            Reeds = 4,
            Obstacles = 5,
            Flowers = 6,
            Leaves = 7,
            Hazards = 8,
            NpcZones = 9,
            ShelterPlants = 10,
        }

        /// <summary>Generates with an asset's numbers, or the <see cref="MarshGenTuning"/> defaults when it is null.</summary>
        public static MarshLayout Generate(int seed, MarshGenSettings settings) =>
            Generate(seed, settings != null ? settings.ToTuning() : new MarshGenTuning());

        public static MarshLayout Generate(int seed, MarshGenTuning tuning)
        {
            if (tuning == null) throw new ArgumentNullException(nameof(tuning));
            MarshGenTuning t = tuning.Sanitized();

            Rect bounds = new Rect(-t.MapSize.x * 0.5f, -t.MapSize.y * 0.5f, t.MapSize.x, t.MapSize.y);
            Rect playable = Rect.MinMaxRect(
                bounds.xMin + t.EdgeMargin, bounds.yMin + t.EdgeMargin,
                bounds.xMax - t.EdgeMargin, bounds.yMax - t.EdgeMargin);

            List<MarshPond> ponds = PlacePonds(seed, t, playable);
            List<MarshPlayerSpawn> spawns = PlacePlayerSpawns(seed, t, playable, ponds);
            List<MarshReedBed> reeds = PlaceReedBeds(seed, t, playable, ponds, spawns);
            List<MarshObstacle> obstacles = PlaceObstacles(seed, t, playable, ponds, spawns);

            var food = new List<MarshFoodPatch>();
            PlaceFood(food, FoodKind.Nectar, t.FlowerPatchDensity, Stream.Flowers, seed, t, playable, ponds);
            PlaceFood(food, FoodKind.Leaf, t.LeafPatchDensity, Stream.Leaves, seed, t, playable, ponds);

            List<MarshHazardSpot> hazards = PlaceHazards(seed, t, playable, ponds, spawns, obstacles);
            List<MarshSpawnZone> zones = PlaceNpcZones(seed, t, playable, ponds, spawns);
            List<MarshShelterPlant> shelters = PlaceShelterPlants(seed, t, playable, ponds, spawns, obstacles, hazards);
            MarshHeightField terrain = BuildTerrain(seed, t, bounds, ponds);

            return new MarshLayout(seed, bounds, playable, terrain, ponds, reeds, obstacles, food, hazards, zones, spawns, shelters);
        }

        /// <summary>
        /// How many of each hazard plant a map with these settings asks for, indexed by <see cref="HazardLook"/>. The
        /// total is <see cref="MarshGenTuning.HazardFrequency"/> per 1000 m² of playable area, split by the type weights
        /// (largest remainder, so the parts add up). A generated layout never has more than this of any type.
        /// </summary>
        public static int[] PlanHazardCounts(MarshGenTuning tuning)
        {
            if (tuning == null) throw new ArgumentNullException(nameof(tuning));
            MarshGenTuning t = tuning.Sanitized();
            var counts = new int[Plants.Length];
            float weightSum = 0f;
            foreach (HazardLook plant in Plants) weightSum += t.HazardWeight(plant);
            int total = DensityCount(t.HazardFrequency, PlayableArea(t));
            if (total == 0 || weightSum <= 0f) return counts;

            var remainders = new float[Plants.Length];
            int assigned = 0;
            for (int i = 0; i < Plants.Length; i++)
            {
                float exact = total * t.HazardWeight(Plants[i]) / weightSum;
                counts[i] = (int)Math.Floor(exact);
                remainders[i] = exact - counts[i];
                assigned += counts[i];
            }

            for (; assigned < total; assigned++)
            {
                int best = -1;
                for (int i = 0; i < Plants.Length; i++)
                {
                    if (t.HazardWeight(Plants[i]) <= 0f) continue;
                    if (best < 0 || remainders[i] > remainders[best]) best = i;
                }
                counts[best]++;
                remainders[best] = -1f;
            }
            return counts;
        }

        // ---------- Ponds ----------

        private static List<MarshPond> PlacePonds(int seed, MarshGenTuning t, Rect playable)
        {
            INpcRandom rng = StreamRandom(seed, Stream.Ponds);
            int target = RangeInclusive(rng, t.PondCountMin, t.PondCountMax);
            var ponds = new List<MarshPond>(target);
            for (int i = 0; i < target; i++)
            {
                for (int attempt = 0; attempt < PlacementAttempts; attempt++)
                {
                    float radius = Range(rng, t.PondRadiusMin, t.PondRadiusMax);
                    float outer = radius * (1f + t.PondIrregularity);
                    if (!TryPointIn(rng, playable, outer, out Vector2 center)) continue;

                    bool clear = true;
                    foreach (MarshPond other in ponds)
                    {
                        if (Closer(center, other.Center, outer + other.OuterRadius + t.PondGap)) { clear = false; break; }
                    }
                    if (!clear) continue;

                    ponds.Add(new MarshPond(center, radius, outer, Shoreline(rng, center, radius, t)));
                    break;
                }
            }
            return ponds;
        }

        private static Vector2[] Shoreline(INpcRandom rng, Vector2 center, float radius, MarshGenTuning t)
        {
            int n = t.PondShapePoints;
            var wobble = new float[n];
            for (int k = 0; k < n; k++) wobble[k] = 1f + Range(rng, -t.PondIrregularity, t.PondIrregularity);

            var points = new Vector2[n];
            double step = Math.PI * 2.0 / n;
            for (int k = 0; k < n; k++)
            {
                // A 1-2-1 blur of the wobble keeps the shore organic instead of spiky, and stays inside the outer radius.
                float scale = (wobble[(k + n - 1) % n] + 2f * wobble[k] + wobble[(k + 1) % n]) * 0.25f;
                double angle = step * (k + Range(rng, -0.3f, 0.3f));
                float r = radius * scale;
                points[k] = new Vector2(center.x + (float)Math.Cos(angle) * r, center.y + (float)Math.Sin(angle) * r);
            }
            return points;
        }

        // ---------- Player spawns ----------

        private static List<MarshPlayerSpawn> PlacePlayerSpawns(int seed, MarshGenTuning t, Rect playable, List<MarshPond> ponds)
        {
            INpcRandom rng = StreamRandom(seed, Stream.Players);
            var spawns = new List<MarshPlayerSpawn>(t.PlayerSpawnCount);
            float minSqr = t.SpawnSafetyRadius * t.SpawnSafetyRadius;
            for (int i = 0; i < t.PlayerSpawnCount; i++)
            {
                // Best of several candidates (farthest from the others) spreads players out instead of clumping them.
                bool found = false;
                Vector2 best = Vector2.zero;
                float bestScore = -1f;
                int valid = 0;
                for (int attempt = 0; attempt < PlacementAttempts * 4 && valid < BestCandidateSamples; attempt++)
                {
                    if (!TryPointIn(rng, playable, SpawnClearance, out Vector2 c)) break;
                    if (InPond(c, ponds, ShoreClearance)) continue;
                    float nearest = float.MaxValue;
                    foreach (MarshPlayerSpawn s in spawns) nearest = Math.Min(nearest, (c - s.Position).sqrMagnitude);
                    if (nearest < minSqr) continue;
                    valid++;
                    if (nearest > bestScore)
                    {
                        bestScore = nearest;
                        best = c;
                        found = true;
                    }
                }
                if (!found) break;
                spawns.Add(new MarshPlayerSpawn(best, YawToward(best, Vector2.zero)));
            }
            return spawns;
        }

        // ---------- Scenery ----------

        private static List<MarshReedBed> PlaceReedBeds(
            int seed, MarshGenTuning t, Rect playable, List<MarshPond> ponds, List<MarshPlayerSpawn> spawns)
        {
            INpcRandom rng = StreamRandom(seed, Stream.Reeds);
            int target = DensityCount(t.ReedBedDensity, PlayableArea(t));
            var reeds = new List<MarshReedBed>(target);
            for (int i = 0; i < target; i++)
            {
                for (int attempt = 0; attempt < PlacementAttempts; attempt++)
                {
                    float radius = Range(rng, t.ReedBedRadiusMin, t.ReedBedRadiusMax);
                    Vector2 c;
                    if (ponds.Count > 0 && rng.NextUnitFloat() < ReedsOnShoreShare)
                    {
                        MarshPond pond = ponds[RangeIndex(rng, ponds.Count)];
                        float distance = pond.Radius + Range(rng, 0f, radius);
                        c = pond.Center + RandomDirection(rng) * distance;
                        if (!Fits(c, radius, playable)) continue;
                    }
                    else if (!TryPointIn(rng, playable, radius, out c)) continue;

                    if (NearSpawn(c, spawns, radius + SpawnClearance)) continue;
                    reeds.Add(new MarshReedBed(c, radius));
                    break;
                }
            }
            return reeds;
        }

        private static List<MarshObstacle> PlaceObstacles(
            int seed, MarshGenTuning t, Rect playable, List<MarshPond> ponds, List<MarshPlayerSpawn> spawns)
        {
            INpcRandom rng = StreamRandom(seed, Stream.Obstacles);
            int target = DensityCount(t.ObstacleDensity, PlayableArea(t));
            var obstacles = new List<MarshObstacle>(target);
            for (int i = 0; i < target; i++)
            {
                for (int attempt = 0; attempt < PlacementAttempts; attempt++)
                {
                    bool isLog = rng.NextUnitFloat() < t.LogShare;
                    float size = isLog ? Range(rng, LogLengthMin, LogLengthMax) : Range(rng, RockSizeMin, RockSizeMax);
                    float radius = size * 0.5f;
                    if (!TryPointIn(rng, playable, radius, out Vector2 c)) continue;
                    if (InPond(c, ponds, radius)) continue;
                    if (NearSpawn(c, spawns, radius + SpawnClearance)) continue;

                    bool clear = true;
                    foreach (MarshObstacle other in obstacles)
                    {
                        if (Closer(c, other.Position, radius + other.Radius + ObstacleGap)) { clear = false; break; }
                    }
                    if (!clear) continue;

                    var kind = isLog ? MarshObstacleKind.Log : MarshObstacleKind.Rock;
                    obstacles.Add(new MarshObstacle(kind, c, Range(rng, 0f, 360f), size));
                    break;
                }
            }
            return obstacles;
        }

        // ---------- Food ----------

        // Stratified: the playable area is cut into roughly square cells and each patch goes in its own cell, so food is
        // spread across the whole map instead of clumping where the random numbers happen to fall.
        private static void PlaceFood(
            List<MarshFoodPatch> into, FoodKind kind, float density, Stream stream,
            int seed, MarshGenTuning t, Rect playable, List<MarshPond> ponds)
        {
            int target = DensityCount(density, PlayableArea(t));
            if (target == 0) return;
            INpcRandom rng = StreamRandom(seed, stream);

            int cols = Math.Max(1, (int)Math.Round(Math.Sqrt(target * playable.width / playable.height)));
            int rows = Math.Max(1, (target + cols - 1) / cols);
            int cells = cols * rows;
            var order = new int[cells];
            for (int i = 0; i < cells; i++) order[i] = i;
            for (int i = cells - 1; i > 0; i--)
            {
                int j = RangeIndex(rng, i + 1);
                int swap = order[i];
                order[i] = order[j];
                order[j] = swap;
            }

            float cellW = playable.width / cols;
            float cellH = playable.height / rows;
            float radius = t.FoodPatchRadius;
            for (int i = 0; i < target; i++)
            {
                int cell = order[i];
                var area = new Rect(playable.xMin + (cell % cols) * cellW, playable.yMin + (cell / cols) * cellH, cellW, cellH);
                for (int attempt = 0; attempt < PlacementAttempts; attempt++)
                {
                    var c = new Vector2(Range(rng, area.xMin, area.xMax), Range(rng, area.yMin, area.yMax));
                    if (!Fits(c, radius, playable)) continue;
                    if (InPond(c, ponds, radius)) continue;
                    into.Add(new MarshFoodPatch(kind, c, radius, RangeInclusive(rng, t.FoodPerPatchMin, t.FoodPerPatchMax)));
                    break;
                }
            }
        }

        // ---------- Hazards ----------

        private static List<MarshHazardSpot> PlaceHazards(
            int seed, MarshGenTuning t, Rect playable, List<MarshPond> ponds,
            List<MarshPlayerSpawn> spawns, List<MarshObstacle> obstacles)
        {
            INpcRandom rng = StreamRandom(seed, Stream.Hazards);
            int[] planned = PlanHazardCounts(t);
            var queue = new List<HazardLook>();
            for (int i = 0; i < Plants.Length; i++)
                for (int k = 0; k < planned[i]; k++) queue.Add(Plants[i]);
            for (int i = queue.Count - 1; i > 0; i--)
            {
                int j = RangeIndex(rng, i + 1);
                HazardLook swap = queue[i];
                queue[i] = queue[j];
                queue[j] = swap;
            }

            var hazards = new List<MarshHazardSpot>(queue.Count);
            foreach (HazardLook plant in queue)
            {
                for (int attempt = 0; attempt < PlacementAttempts; attempt++)
                {
                    if (!TryPointIn(rng, playable, HazardReach, out Vector2 c)) continue;
                    if (InPond(c, ponds, HazardReach)) continue;
                    if (NearSpawn(c, spawns, t.SpawnSafetyRadius)) continue;

                    bool clear = true;
                    foreach (MarshHazardSpot other in hazards)
                    {
                        if (Closer(c, other.Position, t.HazardSpacing)) { clear = false; break; }
                    }
                    if (clear)
                    {
                        foreach (MarshObstacle o in obstacles)
                        {
                            if (Closer(c, o.Position, o.Radius + HazardReach)) { clear = false; break; }
                        }
                    }
                    if (!clear) continue;

                    hazards.Add(new MarshHazardSpot(plant, c, Range(rng, 0f, 360f)));
                    break;
                }
            }
            return hazards;
        }

        // ---------- Shelter plants ----------

        // Pond by pond, skunk cabbages first, then arrowheads. A ray from the pond's centre finds the shoreline in a random
        // direction; the plant goes just past it (bank) or just short of it (shallows), clear of spawns, logs, rocks,
        // hazard plants and the other shelter plants. Their own stream, so tuning them never moves anything else.
        private static List<MarshShelterPlant> PlaceShelterPlants(
            int seed, MarshGenTuning t, Rect playable, List<MarshPond> ponds, List<MarshPlayerSpawn> spawns,
            List<MarshObstacle> obstacles, List<MarshHazardSpot> hazards)
        {
            INpcRandom rng = StreamRandom(seed, Stream.ShelterPlants);
            var plants = new List<MarshShelterPlant>(ponds.Count * (t.SkunkCabbagePerPond + t.ArrowheadPerPond));
            for (int p = 0; p < ponds.Count; p++)
            {
                for (int i = 0; i < t.SkunkCabbagePerPond; i++)
                    TryPlaceShelterPlant(rng, MarshShelterPlantKind.SkunkCabbage, p, t, playable, ponds, spawns, obstacles, hazards, plants);
                for (int i = 0; i < t.ArrowheadPerPond; i++)
                    TryPlaceShelterPlant(rng, MarshShelterPlantKind.Arrowhead, p, t, playable, ponds, spawns, obstacles, hazards, plants);
            }
            return plants;
        }

        private static void TryPlaceShelterPlant(
            INpcRandom rng, MarshShelterPlantKind kind, int pondIndex, MarshGenTuning t, Rect playable, List<MarshPond> ponds,
            List<MarshPlayerSpawn> spawns, List<MarshObstacle> obstacles, List<MarshHazardSpot> hazards, List<MarshShelterPlant> plants)
        {
            MarshPond pond = ponds[pondIndex];
            bool inWater = kind == MarshShelterPlantKind.Arrowhead;
            for (int attempt = 0; attempt < PlacementAttempts; attempt++)
            {
                float size = Range(rng, t.BroadLeafSizeMin, t.BroadLeafSizeMax);
                Vector2 dir = RandomDirection(rng);
                float shore = MarshLayoutQueries.ShoreDistance(pond, dir);
                float distance = inWater ? shore - Range(rng, ShallowsMin, ShallowsMax) : shore + Range(rng, BankReachMin, BankReachMax);
                float yaw = Range(rng, 0f, 360f);
                if (distance <= 0f) continue;

                Vector2 c = pond.Center + dir * distance;
                float reach = MarshShelters.CanopyRadius(kind, size);
                if (!Fits(c, reach, playable)) continue;
                if (inWater ? !MarshLayoutQueries.InWater(pond, c) : InAnyWater(c, ponds)) continue;
                if (NearSpawn(c, spawns, reach + SpawnClearance)) continue;

                bool clear = true;
                foreach (MarshObstacle o in obstacles)
                {
                    if (Closer(c, o.Position, o.Radius + reach)) { clear = false; break; }
                }
                if (clear)
                {
                    foreach (MarshHazardSpot h in hazards)
                    {
                        if (Closer(c, h.Position, HazardReach + reach)) { clear = false; break; }
                    }
                }
                if (clear)
                {
                    foreach (MarshShelterPlant other in plants)
                    {
                        float least = (reach + MarshShelters.CanopyRadius(other.Kind, other.Size)) * ShelterPlantOverlap;
                        if (Closer(c, other.Position, least)) { clear = false; break; }
                    }
                }
                if (!clear) continue;

                plants.Add(new MarshShelterPlant(kind, pondIndex, c, yaw, size));
                return;
            }
        }

        private static bool InAnyWater(Vector2 c, List<MarshPond> ponds)
        {
            foreach (MarshPond pond in ponds)
            {
                if (MarshLayoutQueries.InWater(pond, c)) return true;
            }
            return false;
        }

        // ---------- NPC zones ----------

        private static List<MarshSpawnZone> PlaceNpcZones(
            int seed, MarshGenTuning t, Rect playable, List<MarshPond> ponds, List<MarshPlayerSpawn> spawns)
        {
            INpcRandom rng = StreamRandom(seed, Stream.NpcZones);
            float radius = t.NpcSpawnZoneRadius;
            var zones = new List<MarshSpawnZone>(t.NpcSpawnZoneCount);
            for (int i = 0; i < t.NpcSpawnZoneCount; i++)
            {
                bool found = false;
                Vector2 best = Vector2.zero;
                float bestScore = -1f;
                int valid = 0;
                for (int attempt = 0; attempt < PlacementAttempts * 4 && valid < BestCandidateSamples; attempt++)
                {
                    if (!TryPointIn(rng, playable, radius, out Vector2 c)) break;
                    if (InPond(c, ponds, ShoreClearance)) continue;
                    if (NearSpawn(c, spawns, t.SpawnSafetyRadius + radius)) continue;
                    float nearest = float.MaxValue;
                    foreach (MarshSpawnZone z in zones) nearest = Math.Min(nearest, (c - z.Center).sqrMagnitude);
                    valid++;
                    if (nearest > bestScore)
                    {
                        bestScore = nearest;
                        best = c;
                        found = true;
                    }
                }
                if (!found) break;
                zones.Add(new MarshSpawnZone(best, radius));
            }
            return zones;
        }

        // ---------- Terrain ----------

        private static MarshHeightField BuildTerrain(int seed, MarshGenTuning t, Rect bounds, List<MarshPond> ponds)
        {
            float spacing = t.TerrainSampleSpacing;
            int countX = (int)Math.Ceiling(bounds.width / spacing) + 1;
            int countZ = (int)Math.Ceiling(bounds.height / spacing) + 1;
            int noiseSeed = unchecked(seed ^ ((int)Stream.Terrain * 0x5BD1E995));
            var heights = new float[countX * countZ];
            for (int z = 0; z < countZ; z++)
            {
                for (int x = 0; x < countX; x++)
                {
                    float wx = bounds.xMin + x * spacing;
                    float wz = bounds.yMin + z * spacing;
                    float h = Fbm(noiseSeed, wx / t.TerrainNoiseScale, wz / t.TerrainNoiseScale) * t.TerrainAmplitude;

                    var p = new Vector2(wx, wz);
                    foreach (MarshPond pond in ponds)
                    {
                        float rim = pond.OuterRadius + PondBankWidth;
                        float d = (p - pond.Center).magnitude;
                        if (d >= rim) continue;
                        float k = Mathf.Clamp01((d - pond.Radius * 0.5f) / (rim - pond.Radius * 0.5f));
                        k = k * k * (3f - 2f * k);
                        h = Mathf.Lerp(-t.PondDepth, h, k);
                    }
                    heights[z * countX + x] = h;
                }
            }
            return new MarshHeightField(new Vector2(bounds.xMin, bounds.yMin), spacing, countX, countZ, heights);
        }

        private static float Fbm(int seed, float x, float z) =>
            0.65f * ValueNoise(seed, x, z) + 0.35f * ValueNoise(seed + 1, x * 2.1f + 17.3f, z * 2.1f - 9.7f);

        private static float ValueNoise(int seed, float x, float z)
        {
            int x0 = (int)Math.Floor(x);
            int z0 = (int)Math.Floor(z);
            float tx = x - x0;
            float tz = z - z0;
            tx = tx * tx * (3f - 2f * tx);
            tz = tz * tz * (3f - 2f * tz);
            float a = Mathf.Lerp(Lattice(seed, x0, z0), Lattice(seed, x0 + 1, z0), tx);
            float b = Mathf.Lerp(Lattice(seed, x0, z0 + 1), Lattice(seed, x0 + 1, z0 + 1), tx);
            return Mathf.Lerp(a, b, tz);
        }

        private static float Lattice(int seed, int x, int z)
        {
            unchecked
            {
                uint h = (uint)seed * 0x27D4EB2Du ^ (uint)x * 0x165667B1u ^ (uint)z * 0x9E3779B1u;
                h ^= h >> 15;
                h *= 0x85EBCA6Bu;
                h ^= h >> 13;
                h *= 0xC2B2AE35u;
                h ^= h >> 16;
                return (h >> 8) * (2f / 16777216f) - 1f;
            }
        }

        // ---------- Helpers ----------

        private static INpcRandom StreamRandom(int seed, Stream stream) =>
            new SeededNpcRandom(unchecked(seed ^ ((int)stream * 0x5BD1E995)));

        private static float Range(INpcRandom rng, float min, float max) => min + (max - min) * rng.NextUnitFloat();

        private static int RangeIndex(INpcRandom rng, int count) => Math.Min(count - 1, (int)(rng.NextUnitFloat() * count));

        private static int RangeInclusive(INpcRandom rng, int min, int max) => min + RangeIndex(rng, max - min + 1);

        // Sin and Cos may differ in the last bit between runtimes; this feeds accept/reject decisions, so it sticks to
        // +, *, / and Sqrt, which IEEE 754 makes exact everywhere.
        private static Vector2 RandomDirection(INpcRandom rng)
        {
            while (true)
            {
                float x = Range(rng, -1f, 1f);
                float y = Range(rng, -1f, 1f);
                float sqr = x * x + y * y;
                if (sqr > 0.01f && sqr <= 1f)
                {
                    float length = (float)Math.Sqrt(sqr);
                    return new Vector2(x / length, y / length);
                }
            }
        }

        private static bool TryPointIn(INpcRandom rng, Rect area, float inset, out Vector2 point)
        {
            point = Vector2.zero;
            if (area.width < inset * 2f || area.height < inset * 2f) return false;
            point = new Vector2(Range(rng, area.xMin + inset, area.xMax - inset), Range(rng, area.yMin + inset, area.yMax - inset));
            return true;
        }

        private static bool Fits(Vector2 c, float radius, Rect area) =>
            c.x - radius >= area.xMin && c.x + radius <= area.xMax && c.y - radius >= area.yMin && c.y + radius <= area.yMax;

        private static bool Closer(Vector2 a, Vector2 b, float distance) => (a - b).sqrMagnitude < distance * distance;

        private static bool InPond(Vector2 c, List<MarshPond> ponds, float clearance)
        {
            foreach (MarshPond pond in ponds)
            {
                if (Closer(c, pond.Center, pond.OuterRadius + clearance)) return true;
            }
            return false;
        }

        private static bool NearSpawn(Vector2 c, List<MarshPlayerSpawn> spawns, float distance)
        {
            foreach (MarshPlayerSpawn s in spawns)
            {
                if (Closer(c, s.Position, distance)) return true;
            }
            return false;
        }

        private static float YawToward(Vector2 from, Vector2 to)
        {
            Vector2 d = to - from;
            return d.sqrMagnitude < 1e-6f ? 0f : (float)(Math.Atan2(d.x, d.y) * (180.0 / Math.PI));
        }

        private static float PlayableArea(MarshGenTuning t) =>
            (t.MapSize.x - 2f * t.EdgeMargin) * (t.MapSize.y - 2f * t.EdgeMargin);

        private static int DensityCount(float perThousandSquareMetres, float area) =>
            (int)Math.Round(perThousandSquareMetres * (double)area / 1000.0, MidpointRounding.AwayFromZero);
    }
}
