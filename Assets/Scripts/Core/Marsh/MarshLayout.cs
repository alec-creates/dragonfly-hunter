using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Everything <see cref="MarshGenerator"/> decided for one seed: plain data, no GameObjects. The map is centred on
    /// the world origin; every 2D position is on the ground plane, with <c>x</c> as world X and <c>y</c> as world Z.
    /// Spawners read this to build the scene; the host only has to share <see cref="Seed"/>.
    /// </summary>
    public sealed class MarshLayout
    {
        public MarshLayout(
            int seed,
            Rect bounds,
            Rect playableBounds,
            MarshHeightField terrain,
            List<MarshPond> ponds,
            List<MarshReedBed> reedBeds,
            List<MarshObstacle> obstacles,
            List<MarshFoodPatch> foodPatches,
            List<MarshHazardSpot> hazards,
            List<MarshSpawnZone> npcSpawnZones,
            List<MarshPlayerSpawn> playerSpawns,
            List<MarshShelterPlant> shelterPlants = null)
        {
            Seed = seed;
            Bounds = bounds;
            PlayableBounds = playableBounds;
            Terrain = terrain;
            Ponds = ponds;
            ReedBeds = reedBeds;
            Obstacles = obstacles;
            FoodPatches = foodPatches;
            Hazards = hazards;
            NpcSpawnZones = npcSpawnZones;
            PlayerSpawns = playerSpawns;
            ShelterPlants = shelterPlants ?? new List<MarshShelterPlant>();
        }

        public int Seed { get; }

        /// <summary>The whole map, inside the terrarium glass.</summary>
        public Rect Bounds { get; }

        /// <summary><see cref="Bounds"/> shrunk by the edge margin. Every placed thing, with its radius, fits in here.</summary>
        public Rect PlayableBounds { get; }

        public MarshHeightField Terrain { get; }
        public IReadOnlyList<MarshPond> Ponds { get; }
        public IReadOnlyList<MarshReedBed> ReedBeds { get; }
        public IReadOnlyList<MarshObstacle> Obstacles { get; }
        public IReadOnlyList<MarshFoodPatch> FoodPatches { get; }
        public IReadOnlyList<MarshHazardSpot> Hazards { get; }
        public IReadOnlyList<MarshSpawnZone> NpcSpawnZones { get; }
        public IReadOnlyList<MarshPlayerSpawn> PlayerSpawns { get; }

        /// <summary>Broad-leaf plants by the ponds (skunk cabbage on the banks, arrowhead in the shallows).</summary>
        public IReadOnlyList<MarshShelterPlant> ShelterPlants { get; }

        /// <summary>
        /// A fingerprint of the whole layout, rounded to millimetres. A client can compare it with the host's to catch a
        /// layout that came out differently (another settings asset, or a float difference on an unusual platform).
        /// </summary>
        public ulong ComputeHash()
        {
            ulong h = 14695981039346656037UL;
            Mix(ref h, Seed);
            Mix(ref h, Bounds.xMin); Mix(ref h, Bounds.yMin); Mix(ref h, Bounds.width); Mix(ref h, Bounds.height);

            Mix(ref h, Terrain.CountX);
            Mix(ref h, Terrain.CountZ);
            for (int z = 0; z < Terrain.CountZ; z++)
                for (int x = 0; x < Terrain.CountX; x++)
                    Mix(ref h, Terrain[x, z]);

            Mix(ref h, Ponds.Count);
            foreach (MarshPond pond in Ponds)
            {
                Mix(ref h, pond.Center); Mix(ref h, pond.Radius); Mix(ref h, pond.OuterRadius);
                Mix(ref h, pond.Outline.Count);
                foreach (Vector2 p in pond.Outline) Mix(ref h, p);
            }

            Mix(ref h, ReedBeds.Count);
            foreach (MarshReedBed r in ReedBeds) { Mix(ref h, r.Center); Mix(ref h, r.Radius); }

            Mix(ref h, Obstacles.Count);
            foreach (MarshObstacle o in Obstacles) { Mix(ref h, (int)o.Kind); Mix(ref h, o.Position); Mix(ref h, o.Yaw); Mix(ref h, o.Size); }

            Mix(ref h, FoodPatches.Count);
            foreach (MarshFoodPatch f in FoodPatches) { Mix(ref h, (int)f.Kind); Mix(ref h, f.Center); Mix(ref h, f.Radius); Mix(ref h, f.Count); }

            Mix(ref h, Hazards.Count);
            foreach (MarshHazardSpot s in Hazards) { Mix(ref h, (int)s.Plant); Mix(ref h, s.Position); Mix(ref h, s.Yaw); }

            Mix(ref h, NpcSpawnZones.Count);
            foreach (MarshSpawnZone z in NpcSpawnZones) { Mix(ref h, z.Center); Mix(ref h, z.Radius); }

            Mix(ref h, PlayerSpawns.Count);
            foreach (MarshPlayerSpawn p in PlayerSpawns) { Mix(ref h, p.Position); Mix(ref h, p.Yaw); }

            Mix(ref h, ShelterPlants.Count);
            foreach (MarshShelterPlant s in ShelterPlants)
            {
                Mix(ref h, (int)s.Kind); Mix(ref h, s.PondIndex); Mix(ref h, s.Position); Mix(ref h, s.Yaw); Mix(ref h, s.Size);
            }
            return h;
        }

        private static void Mix(ref ulong h, int value)
        {
            unchecked
            {
                uint v = (uint)value;
                for (int i = 0; i < 4; i++)
                {
                    h ^= (byte)(v >> (i * 8));
                    h *= 1099511628211UL;
                }
            }
        }

        private static void Mix(ref ulong h, float value) => Mix(ref h, Mathf.RoundToInt(value * 1000f));

        private static void Mix(ref ulong h, Vector2 value)
        {
            Mix(ref h, value.x);
            Mix(ref h, value.y);
        }
    }
}
