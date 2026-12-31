using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The places in a generated marsh where adult action gathers: a point on the bank of every pond (the lily ponds), the
    /// largest logs and rocks (the fallen logs and big rocks the hand-made marsh had as landmarks), and the middle of the
    /// apex territory, so a crowned bug can feed without leaving. NPC bugs and flies
    /// spawn round these instead of evenly over the map, so an adult that flies from one to the next meets prey or a
    /// threat every few seconds rather than crossing empty ground. All positions are world X/Z inside the playable bounds,
    /// on land except where a pond covers the territory's middle. It is no perch, so no ambusher is sent to wait there.
    /// Maths only.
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

        /// <summary>
        /// Common flies the apex territory is kept at. A few hotspots share each area's flies, so its turn alone could leave it
        /// with one; the rest are moved in from far off, never added.
        /// </summary>
        public const int TerritoryFlies = 3;
        /// <summary>Moths that live in the apex territory, for a mantis there: new moths go to it first until it has them.</summary>
        public const int TerritoryMoths = 2;
        /// <summary>
        /// Prey sent to the apex territory may appear this far from its middle and flies in: wider than the circle, so there is
        /// a spot out of sight behind a player who stands in it.
        /// </summary>
        public const float TerritoryArrival = 16f;
        // A home this close to the territory's middle is in it: the box round it still covers most of the circle.
        private const float TerritoryHomeReach = 4f;

        /// <summary>
        /// An NPC's home is at least this far, in metres, inside the playable area. No more than that, so a home near the
        /// glass is still at the hotspot or perch it was given.
        /// </summary>
        public const float NpcHomeInset = 5f;
        /// <summary>
        /// NPCs may fly this far past the playable area. With the inset it makes room for the widest patrol ring (8 m) round
        /// any home, and the map's edge margin still keeps them off the glass.
        /// </summary>
        public const float NpcEdgeReach = 3f;
        // How far from a perch's edge an ambusher waits, in metres: clear of the log or rock, within a stalk of whoever lands.
        private const float PerchGapMin = 0.5f;
        private const float PerchGapMax = 2f;

        private static readonly List<int> Order = new List<int>();

        /// <summary>
        /// Fills <paramref name="into"/> with <paramref name="layout"/>'s hotspots: each pond's bank (on the side facing the
        /// map's centre, where the action crosses), then the <see cref="MaxObstacles"/> largest logs and rocks, then the apex
        /// territory. Same layout, same list.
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
            into.Add(ApexTerritory.CenterOf(playable));
        }

        /// <summary>Whether a bug that roams round <paramref name="home"/> lives in the apex territory centred on <paramref name="territory"/>.</summary>
        public static bool LivesInTerritory(Vector2 home, Vector2 territory) =>
            (home - territory).sqrMagnitude <= TerritoryHomeReach * TerritoryHomeReach;

        /// <summary>Where prey sent to the apex territory appears, from two rolls in 0 to 1: anywhere within <see cref="TerritoryArrival"/>.</summary>
        public static Vector2 ArrivalPoint(Vector2 territory, float u, float v) =>
            MarshLayoutQueries.PointInZone(new MarshSpawnZone(territory, TerritoryArrival), u, v);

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

        /// <summary>True when <paramref name="point"/> is inside the footprint of any log or rock, not just the one it waits beside.</summary>
        public static bool InsideObstacle(MarshLayout layout, Vector2 point)
        {
            for (int i = 0; i < layout.Obstacles.Count; i++)
            {
                MarshObstacle obstacle = layout.Obstacles[i];
                if ((obstacle.Position - point).sqrMagnitude < obstacle.Radius * obstacle.Radius) return true;
            }
            return false;
        }

        /// <summary>The world X/Z area NPCs may fly over: the playable area plus <see cref="NpcEdgeReach"/>, never past the map.</summary>
        public static Rect NpcBounds(MarshLayout layout)
        {
            Rect p = layout.PlayableBounds;
            Rect map = layout.Bounds;
            return Rect.MinMaxRect(
                Mathf.Max(map.xMin, p.xMin - NpcEdgeReach), Mathf.Max(map.yMin, p.yMin - NpcEdgeReach),
                Mathf.Min(map.xMax, p.xMax + NpcEdgeReach), Mathf.Min(map.yMax, p.yMax + NpcEdgeReach));
        }

        /// <summary>Fills <paramref name="into"/> with the hotspots inside a box on the ground, such as one fly spawner's area.</summary>
        public static void InArea(IReadOnlyList<Vector2> spots, Vector3 centre, Vector3 halfSize, List<Vector2> into)
        {
            into.Clear();
            for (int i = 0; i < spots.Count; i++)
            {
                if (Mathf.Abs(spots[i].x - centre.x) <= halfSize.x && Mathf.Abs(spots[i].y - centre.z) <= halfSize.z) into.Add(spots[i]);
            }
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
