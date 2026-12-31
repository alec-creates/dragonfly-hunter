using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The places in a generated marsh where adult action gathers: a point on the bank of every pond (the lily ponds) and
    /// the largest logs and rocks (the fallen logs and big rocks the hand-made marsh had as landmarks). NPC bugs and flies
    /// spawn round these instead of evenly over the map, so an adult that flies from one to the next meets prey or a
    /// threat every few seconds rather than crossing empty ground. All positions are world X/Z on land, inside the
    /// playable bounds. Maths only.
    /// </summary>
    public static class MarshHotspots
    {
        /// <summary>The most logs and rocks that count as hotspots, largest first.</summary>
        public const int MaxObstacles = 6;
        /// <summary>Metres past a pond's shoreline its bank hotspot sits, so it is on land.</summary>
        public const float ShoreGap = 2.5f;
        /// <summary>Spawns near a hotspot land within this many metres of it.</summary>
        public const float SpawnRadius = 7f;
        /// <summary>Share of NPC and fly spawns placed round a hotspot; the rest keep their usual spread for variety.</summary>
        public const float SpawnShare = 0.75f;

        /// <summary>Half size, in metres, of the box an NPC keeps to, so its home stays at the place it was put.</summary>
        public const float NpcRoamHalfSize = 12f;
        /// <summary>The same for an ambusher beside a perch: small enough that it never leaves the perch unguarded.</summary>
        public const float PerchGuardHalfSize = 6f;
        // How far from a perch's edge an ambusher waits, in metres: clear of the log or rock, within a stalk of whoever lands.
        private const float PerchGapMin = 0.5f;
        private const float PerchGapMax = 2f;

        private static readonly List<int> Order = new List<int>();

        /// <summary>
        /// Fills <paramref name="into"/> with <paramref name="layout"/>'s hotspots: each pond's bank (on the side facing the
        /// map's centre, where the action crosses), then the <see cref="MaxObstacles"/> largest logs and rocks. Same layout,
        /// same list.
        /// </summary>
        public static void Collect(MarshLayout layout, List<Vector2> into)
        {
            into.Clear();
            if (layout == null) return;
            Rect playable = layout.PlayableBounds;
            for (int i = 0; i < layout.Ponds.Count; i++)
            {
                MarshPond pond = layout.Ponds[i];
                Vector2 toCentre = playable.center - pond.Center;
                Vector2 dir = toCentre.sqrMagnitude > 1e-4f ? toCentre.normalized : Vector2.right;
                float shore = MarshLayoutQueries.ShoreDistance(pond, dir);
                into.Add(Clamp(pond.Center + dir * (shore + ShoreGap), playable));
            }

            Order.Clear();
            for (int i = 0; i < layout.Obstacles.Count; i++) Order.Add(i);
            IReadOnlyList<MarshObstacle> obstacles = layout.Obstacles;
            // Largest first; ties keep generator order so every machine agrees.
            Order.Sort((a, b) =>
            {
                int bySize = obstacles[b].Size.CompareTo(obstacles[a].Size);
                return bySize != 0 ? bySize : a.CompareTo(b);
            });
            for (int i = 0; i < Order.Count && i < MaxObstacles; i++)
                into.Add(Clamp(obstacles[Order[i]].Position, playable));
        }

        /// <summary>
        /// Fills <paramref name="into"/> with the places a flyer rests, each with its footprint radius: every log and rock,
        /// then every reed bed. An NPC mantis waits beside one of these.
        /// </summary>
        public static void CollectPerches(MarshLayout layout, List<MarshSpawnZone> into)
        {
            into.Clear();
            if (layout == null) return;
            for (int i = 0; i < layout.Obstacles.Count; i++)
                into.Add(new MarshSpawnZone(layout.Obstacles[i].Position, layout.Obstacles[i].Radius));
            for (int i = 0; i < layout.ReedBeds.Count; i++)
                into.Add(new MarshSpawnZone(layout.ReedBeds[i].Center, layout.ReedBeds[i].Radius));
        }

        /// <summary>A waiting spot just outside <paramref name="perch"/>'s footprint, kept inside <paramref name="playable"/>. Rolls are 0 to 1.</summary>
        public static Vector2 PointBeside(MarshSpawnZone perch, float rollAngle, float rollGap, Rect playable)
        {
            float angle = rollAngle * Mathf.PI * 2f;
            float reach = perch.Radius + Mathf.Lerp(PerchGapMin, PerchGapMax, rollGap);
            return Clamp(perch.Center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * reach, playable);
        }

        /// <summary>True when a spawn rolled <paramref name="roll"/> (0 to 1) goes to a hotspot.</summary>
        public static bool GoesToHotspot(float roll, int hotspotCount) => hotspotCount > 0 && roll < SpawnShare;

        /// <summary>The hotspot a value in [0, 1) picks from <paramref name="count"/>.</summary>
        public static int Pick(float roll, int count) => count <= 0 ? -1 : Mathf.Clamp(Mathf.FloorToInt(Mathf.Clamp01(roll) * count), 0, count - 1);

        /// <summary>A spawn point round <paramref name="hotspot"/>: uniform over a disc of <see cref="SpawnRadius"/>, kept inside <paramref name="playable"/>.</summary>
        public static Vector2 PointNear(Vector2 hotspot, float u, float v, Rect playable) =>
            Clamp(MarshLayoutQueries.PointInZone(new MarshSpawnZone(hotspot, SpawnRadius), Mathf.Clamp01(u), Mathf.Clamp01(v)), playable);

        /// <summary>
        /// Seconds a flyer at <paramref name="speed"/> needs to cover the average gap between neighbouring hotspots on a
        /// map of <paramref name="mapArea"/> square metres: how long until the next encounter while moving.
        /// </summary>
        public static float SecondsBetween(int hotspotCount, float mapArea, float speed)
        {
            if (hotspotCount <= 0 || !(mapArea > 0f) || !(speed > 0f)) return float.PositiveInfinity;
            // Points spread over an area sit about sqrt(area / count) apart; the spawn disc shortens the trip on both ends.
            float gap = Mathf.Max(0f, Mathf.Sqrt(mapArea / hotspotCount) - SpawnRadius);
            return gap / speed;
        }

        // A hair inside the far edges: Rect.Contains leaves xMax and yMax out.
        private const float EdgeInset = 0.01f;

        private static Vector2 Clamp(Vector2 point, Rect playable) =>
            new Vector2(
                Mathf.Clamp(point.x, playable.xMin, Mathf.Max(playable.xMin, playable.xMax - EdgeInset)),
                Mathf.Clamp(point.y, playable.yMin, Mathf.Max(playable.yMin, playable.yMax - EdgeInset)));
    }
}
