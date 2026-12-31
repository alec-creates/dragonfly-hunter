using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Questions the scene asks of a generated <see cref="MarshLayout"/>: where the water sits, where each food item in a
    /// patch grows, which pond is the goal, where a new adult can appear safely, and where NPCs of a species may roam.
    /// Plain and deterministic, so every machine that builds the same seed puts everything in the same place.
    /// </summary>
    public static class MarshLayoutQueries
    {
        /// <summary>The water surface stays this far under the lowest point of the shoreline, so its edge never floats.</summary>
        public const float WaterBelowShore = 0.05f;

        /// <summary>A juvenile further than this under the ground (the nymph pond) does not emerge where it is.</summary>
        public const float BuriedDepth = 1f;

        /// <summary>A new adult never appears within this many metres of a hazard plant.</summary>
        public const float HazardKeepOff = 3f;

        public static float GroundAt(MarshLayout layout, Vector2 point) => layout.Terrain.SampleHeight(point.x, point.y);

        /// <summary>The height of a pond's flat water: just under the lowest shoreline point, and always above its bed.</summary>
        public static float WaterLevel(MarshLayout layout, MarshPond pond)
        {
            float lowest = float.MaxValue;
            IReadOnlyList<Vector2> outline = pond.Outline;
            for (int i = 0; i < outline.Count; i++) lowest = Mathf.Min(lowest, GroundAt(layout, outline[i]));
            if (outline.Count == 0) lowest = GroundAt(layout, pond.Center);
            float bed = GroundAt(layout, pond.Center);
            return Mathf.Max(lowest - WaterBelowShore, bed + 0.05f);
        }

        /// <summary>
        /// How far the shoreline is from the pond's centre in <paramref name="direction"/> (a unit X/Z vector): the nearest
        /// crossing of that ray with the outline, or the nominal radius if it somehow misses. Only +, -, * and / so the
        /// generator can use it in accept/reject decisions and get the same answer on every machine.
        /// </summary>
        public static float ShoreDistance(MarshPond pond, Vector2 direction)
        {
            IReadOnlyList<Vector2> outline = pond.Outline;
            float best = float.MaxValue;
            for (int i = 0; i < outline.Count; i++)
            {
                Vector2 a = outline[i];
                Vector2 e = outline[(i + 1) % outline.Count] - a;
                float denom = direction.x * e.y - direction.y * e.x;
                if (denom > -1e-9f && denom < 1e-9f) continue;
                Vector2 w = a - pond.Center;
                float t = (w.x * e.y - w.y * e.x) / denom;
                float u = (w.x * direction.y - w.y * direction.x) / denom;
                if (t > 0f && u >= 0f && u <= 1f && t < best) best = t;
            }
            return best < float.MaxValue ? best : pond.Radius;
        }

        /// <summary>True when <paramref name="point"/> (world X/Z) is inside the pond's shoreline.</summary>
        public static bool InWater(MarshPond pond, Vector2 point)
        {
            IReadOnlyList<Vector2> outline = pond.Outline;
            bool inside = false;
            for (int i = 0, j = outline.Count - 1; i < outline.Count; j = i++)
            {
                Vector2 a = outline[i];
                Vector2 b = outline[j];
                if ((a.y > point.y) != (b.y > point.y) && point.x < (b.x - a.x) * (point.y - a.y) / (b.y - a.y) + a.x)
                    inside = !inside;
            }
            return inside;
        }

        /// <summary>True when <paramref name="point"/> (world X/Z) is inside any pond's shoreline.</summary>
        public static bool InWater(MarshLayout layout, Vector2 point)
        {
            for (int i = 0; i < layout.Ponds.Count; i++)
            {
                MarshPond pond = layout.Ponds[i];
                if ((point - pond.Center).sqrMagnitude <= pond.OuterRadius * pond.OuterRadius && InWater(pond, point)) return true;
            }
            return false;
        }

        /// <summary>The height of what a falling body meets at <paramref name="point"/> (world X/Z): the ground, or a pond's water.</summary>
        public static float SurfaceAt(MarshLayout layout, Vector2 point)
        {
            float surface = GroundAt(layout, point);
            for (int i = 0; i < layout.Ponds.Count; i++)
            {
                if (InWater(layout.Ponds[i], point)) surface = Mathf.Max(surface, WaterLevel(layout, layout.Ponds[i]));
            }
            return surface;
        }

        /// <summary>The pond furthest north (largest Z): eggs are laid there. -1 when the marsh has no pond.</summary>
        public static int GoalPondIndex(MarshLayout layout)
        {
            int best = -1;
            for (int i = 0; i < layout.Ponds.Count; i++)
            {
                if (best < 0 || layout.Ponds[i].Center.y > layout.Ponds[best].Center.y) best = i;
            }
            return best;
        }

        /// <summary>
        /// Where each item of food patch <paramref name="patchIndex"/> grows, in world X/Z: spread over the patch on a
        /// jittered spiral so items never pile up. The same seed and patch always give the same points.
        /// </summary>
        public static void FoodItems(MarshLayout layout, int patchIndex, List<Vector2> into)
        {
            into.Clear();
            MarshFoodPatch patch = layout.FoodPatches[patchIndex];
            var rng = new SeededNpcRandom(unchecked(layout.Seed * 31 + patchIndex * 7919 + 101));
            float turn = rng.NextUnitFloat() * Mathf.PI * 2f;
            const float Golden = 2.39996323f;
            for (int i = 0; i < patch.Count; i++)
            {
                float r = patch.Radius * Mathf.Sqrt((i + 0.5f) / patch.Count) * (0.8f + 0.2f * rng.NextUnitFloat());
                float a = turn + i * Golden + (rng.NextUnitFloat() - 0.5f) * 0.6f;
                into.Add(new Vector2(patch.Center.x + Mathf.Cos(a) * r, patch.Center.y + Mathf.Sin(a) * r));
            }
        }

        /// <summary>A value in [0, 1) fixed for one item of one patch, for its height or size.</summary>
        public static float ItemVariation(MarshLayout layout, int patchIndex, int item)
        {
            var rng = new SeededNpcRandom(unchecked(layout.Seed * 17 + patchIndex * 104729 + item * 31 + 7));
            return rng.NextUnitFloat();
        }

        /// <summary>How far <paramref name="point"/> (world X/Z) is from the nearest pond's shoreline, outside it (0 in the water).</summary>
        public static float NearestShoreDistance(MarshLayout layout, Vector2 point)
        {
            float best = float.MaxValue;
            for (int i = 0; i < layout.Ponds.Count; i++)
            {
                MarshPond pond = layout.Ponds[i];
                Vector2 off = point - pond.Center;
                float d = off.magnitude;
                float shore = d > 1e-4f ? ShoreDistance(pond, off / d) : 0f;
                float gap = d - shore;
                if (gap < best) best = gap;
            }
            return best < float.MaxValue ? Mathf.Max(0f, best) : float.MaxValue;
        }

        /// <summary>Nectar flowers on a pond's bank are never taller than this (m), so they do not wall off the water.</summary>
        public const float BankFlowerMaxHeight = 1.0f;
        /// <summary>From this far off a shore (m) a nectar flower may reach its full height again.</summary>
        public const float BankFlowerClearDistance = 16f;

        /// <summary>
        /// A nectar flower's height (m, ground to cap) for variation <paramref name="v"/> (0 to 1): 0.8 to 2.4 m (the rare
        /// bloom 0.8 to 1.4 m), but no taller than <see cref="BankFlowerMaxHeight"/> within 4 m of a pond, easing back to full
        /// height by <see cref="BankFlowerClearDistance"/>, so the view across a pond from its bank stays open.
        /// </summary>
        public static float NectarFlowerHeight(MarshLayout layout, Vector2 point, float v, bool rare)
        {
            float h = rare ? 0.8f + v * 0.6f : 0.8f + v * 1.6f;
            float shore = NearestShoreDistance(layout, point);
            float cap = Mathf.Lerp(BankFlowerMaxHeight, 2.4f, Mathf.InverseLerp(4f, BankFlowerClearDistance, shore));
            return Mathf.Min(h, cap);
        }

        /// <summary>The nectar patch that holds the marsh's one rare bloom, or -1 when there is no nectar patch.</summary>
        public static int RareBloomPatch(MarshLayout layout)
        {
            int count = 0;
            for (int i = 0; i < layout.FoodPatches.Count; i++)
                if (layout.FoodPatches[i].Kind == FoodKind.Nectar) count++;
            if (count == 0) return -1;
            int pick = (int)(unchecked((uint)layout.Seed) % (uint)count);
            for (int i = 0; i < layout.FoodPatches.Count; i++)
            {
                if (layout.FoodPatches[i].Kind != FoodKind.Nectar) continue;
                if (pick-- == 0) return i;
            }
            return -1;
        }

        /// <summary>
        /// The patch of <paramref name="kind"/> whose box of <paramref name="halfSize"/> (X/Z) holds the most patches of
        /// that kind: the best home for a bug that keeps to such a box, like the moth larva. -1 when there is none.
        /// </summary>
        public static int RichestPatch(MarshLayout layout, FoodKind kind, Vector2 halfSize)
        {
            int best = -1;
            int bestCount = -1;
            IReadOnlyList<MarshFoodPatch> patches = layout.FoodPatches;
            for (int i = 0; i < patches.Count; i++)
            {
                if (patches[i].Kind != kind) continue;
                int inside = 0;
                for (int j = 0; j < patches.Count; j++)
                {
                    if (patches[j].Kind != kind) continue;
                    Vector2 d = patches[j].Center - patches[i].Center;
                    if (Mathf.Abs(d.x) <= halfSize.x && Mathf.Abs(d.y) <= halfSize.y) inside += patches[j].Count;
                }
                if (inside > bestCount)
                {
                    bestCount = inside;
                    best = i;
                }
            }
            return best;
        }

        /// <summary>How thick a log is drawn, in metres: its length sets it, within sensible bounds.</summary>
        public static float LogThickness(MarshObstacle log) => Mathf.Clamp(log.Size * 0.11f, 0.35f, 0.75f);

        /// <summary>A log's centre line sits this far above the ground, so it looks half sunk in.</summary>
        public static float LogLift(MarshObstacle log) => LogThickness(log) * 0.35f;

        /// <summary>Height of the top of a log above the ground under its middle.</summary>
        public static float LogTop(MarshObstacle log) => LogLift(log) + LogThickness(log) * 0.5f;

        /// <summary>The unit ground direction (world X/Z) a log lies along, for a log turned by its yaw.</summary>
        public static Vector2 LogAxis(MarshObstacle log)
        {
            float yaw = log.Yaw * Mathf.Deg2Rad;
            return new Vector2(Mathf.Cos(yaw), -Mathf.Sin(yaw));
        }

        /// <summary>A rock's centre sits this far above the ground.</summary>
        public static float RockLift(MarshObstacle rock) => rock.Size * 0.12f;

        /// <summary>Height of the top of a rock above the ground under it.</summary>
        public static float RockTop(MarshObstacle rock) => RockLift(rock) + rock.Size * 0.55f * 0.5f;

        /// <summary>The widest reed bed, or -1 when the marsh has none.</summary>
        public static int LargestReedBed(MarshLayout layout)
        {
            int best = -1;
            for (int i = 0; i < layout.ReedBeds.Count; i++)
            {
                if (best < 0 || layout.ReedBeds[i].Radius > layout.ReedBeds[best].Radius) best = i;
            }
            return best;
        }

        /// <summary>Player start <paramref name="slot"/> (wrapping), at <paramref name="height"/> above the ground.</summary>
        public static Vector3 PlayerStart(MarshLayout layout, ulong slot, float height)
        {
            if (layout.PlayerSpawns.Count == 0) return new Vector3(0f, GroundAt(layout, Vector2.zero) + height, 0f);
            MarshPlayerSpawn spawn = layout.PlayerSpawns[(int)(slot % (ulong)layout.PlayerSpawns.Count)];
            return new Vector3(spawn.Position.x, GroundAt(layout, spawn.Position) + height, spawn.Position.y);
        }

        /// <summary>The player start nearest <paramref name="point"/>, at <paramref name="height"/> above the ground.</summary>
        public static Vector3 NearestPlayerStart(MarshLayout layout, Vector2 point, float height)
        {
            int best = -1;
            float bestSqr = float.MaxValue;
            for (int i = 0; i < layout.PlayerSpawns.Count; i++)
            {
                float sqr = (layout.PlayerSpawns[i].Position - point).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = i;
                }
            }
            return best < 0 ? PlayerStart(layout, 0, height) : PlayerStart(layout, (ulong)best, height);
        }

        public static bool NearHazard(MarshLayout layout, Vector2 point, float radius)
        {
            float sqr = radius * radius;
            for (int i = 0; i < layout.Hazards.Count; i++)
                if ((layout.Hazards[i].Position - point).sqrMagnitude < sqr) return true;
            return false;
        }

        /// <summary>
        /// Where a new adult should appear when its juvenile was at <paramref name="juvenileAt"/> and it would appear at
        /// <paramref name="wanted"/>: there, lifted clear of the ground, unless the juvenile was buried (a dragonfly nymph
        /// in the pond under the marsh), or the spot is outside the glass or next to a hazard plant. Then it is the
        /// player start nearest <paramref name="wanted"/>, <paramref name="height"/> above the ground.
        /// </summary>
        public static Vector3 SafeAdultStart(MarshLayout layout, Vector3 juvenileAt, Vector3 wanted, float height)
        {
            var flat = new Vector2(wanted.x, wanted.z);
            float ground = GroundAt(layout, flat);
            bool buried = juvenileAt.y < GroundAt(layout, new Vector2(juvenileAt.x, juvenileAt.z)) - BuriedDepth;
            bool outside = !layout.PlayableBounds.Contains(flat);
            if (buried || outside || NearHazard(layout, flat, HazardKeepOff)) return NearestPlayerStart(layout, flat, height);
            return new Vector3(wanted.x, Mathf.Max(wanted.y, ground + 1f), wanted.z);
        }

        /// <summary>A point in a spawn zone from two values in [0, 1): uniform over the disc.</summary>
        public static Vector2 PointInZone(MarshSpawnZone zone, float u, float v)
        {
            float r = zone.Radius * Mathf.Sqrt(u);
            float a = v * Mathf.PI * 2f;
            return new Vector2(zone.Center.x + Mathf.Cos(a) * r, zone.Center.y + Mathf.Sin(a) * r);
        }

        /// <summary>
        /// The box an NPC that appeared in <paramref name="zone"/> roams: its species' usual half size, centred on the
        /// zone and slid (and if need be shrunk) to stay inside <paramref name="playable"/>. Y is left to the caller.
        /// </summary>
        public static void NpcArea(MarshSpawnZone zone, Vector3 speciesHalfSize, Rect playable, out Vector2 centre, out Vector3 halfSize)
        {
            float hx = Mathf.Min(Mathf.Max(speciesHalfSize.x, 0f), playable.width * 0.5f);
            float hz = Mathf.Min(Mathf.Max(speciesHalfSize.z, 0f), playable.height * 0.5f);
            halfSize = new Vector3(hx, speciesHalfSize.y, hz);
            centre = new Vector2(
                Mathf.Clamp(zone.Center.x, playable.xMin + hx, playable.xMax - hx),
                Mathf.Clamp(zone.Center.y, playable.yMin + hz, playable.yMax - hz));
        }
    }
}
