using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Places the marsh's ambient life from a <see cref="MarshLayout"/>: lily pads on the ponds, firefly swarms, glow
    /// fungus, gnat clouds and the spots where sunbeams come down. Cosmetic only (the layout hash does not cover it),
    /// but seeded from the layout, so every machine that builds the same marsh sees the same marsh.
    /// </summary>
    public static class MarshAmbientPlanner
    {
        /// <summary>
        /// The ground direction (world X/Z) pointing away from the midday sun of the marsh day cycle (key light at 52°
        /// elevation, -30° yaw). Fixed rather than read from the live sun, so host and clients place beams alike.
        /// </summary>
        public static readonly Vector2 MiddayAwayFromSun = AwayFrom(Quaternion.Euler(52f, -30f, 0f) * Vector3.forward);

        private const int LilySalt = 0x11A7;
        private const int FireflySalt = 0x2F1F;
        private const int SwarmSalt = 0x3A77;
        private const int GlowSalt = 0x4B10;
        private const int BeamSalt = 0x5AF7;
        // Lily pads float this far above the water, each a hair higher than the last so overlaps never flicker.
        private const float PadLift = 0.012f;
        private const float PadStep = 0.0015f;

        public static MarshAmbientLayout Plan(MarshLayout layout, MarshAmbientTuning tuning) =>
            Plan(layout, tuning, MiddayAwayFromSun);

        /// <param name="awayFromSun">Ground direction the sunlight travels; beams land on this side of the reeds.</param>
        public static MarshAmbientLayout Plan(MarshLayout layout, MarshAmbientTuning tuning, Vector2 awayFromSun)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            MarshAmbientTuning t = (tuning ?? new MarshAmbientTuning()).Sanitized();
            Vector2 away = awayFromSun.sqrMagnitude > 1e-6f ? awayFromSun.normalized : MiddayAwayFromSun;

            var pads = new List<MarshLilyPad>();
            for (int i = 0; i < layout.Ponds.Count; i++) PlaceLilyPads(layout, i, t, pads);

            return new MarshAmbientLayout(
                pads,
                PlaceFireflies(layout, t),
                PlaceFlySwarms(layout, t),
                PlaceGlow(layout, t, away),
                PlaceSunbeams(layout, t, away),
                SunOccluders(layout, t));
        }

        /// <summary>The distance from a pond's centre to the nearest point of its shoreline.</summary>
        public static float ShoreClearance(MarshPond pond)
        {
            IReadOnlyList<Vector2> outline = pond.Outline;
            if (outline.Count < 2) return pond.Radius;
            float best = float.MaxValue;
            for (int i = 0; i < outline.Count; i++)
            {
                float d = DistanceToSegment(pond.Center, outline[i], outline[(i + 1) % outline.Count]);
                if (d < best) best = d;
            }
            return best;
        }

        // ---------- Lily pads ----------

        private static void PlaceLilyPads(MarshLayout layout, int pondIndex, MarshAmbientTuning t, List<MarshLilyPad> into)
        {
            MarshPond pond = layout.Ponds[pondIndex];
            float reach = ShoreClearance(pond) - t.LilyPadShoreGap;
            if (reach < t.LilyPadSizeMin || t.LilyPadCoverage <= 0f || t.LilyPadsPerPondMax == 0) return;

            float water = MarshLayoutQueries.WaterLevel(layout, pond);
            var rng = Rng(layout, LilySalt, pondIndex);
            float target = t.LilyPadCoverage * Mathf.PI * reach * reach;
            float covered = 0f;
            int start = into.Count;
            int attempts = t.LilyPadsPerPondMax * 12;
            for (int a = 0; a < attempts && covered < target && into.Count - start < t.LilyPadsPerPondMax; a++)
            {
                // Small pads are commoner than big ones.
                float u = rng.NextUnitFloat();
                float r = Mathf.Lerp(t.LilyPadSizeMin, t.LilyPadSizeMax, u * u);
                float angle = rng.NextUnitFloat() * Mathf.PI * 2f;
                var dir = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                int placed = into.Count - start;
                Vector2 p;
                if (placed > 0 && rng.NextUnitFloat() < t.LilyPadClumping)
                {
                    MarshLilyPad near = into[start + Mathf.Min(placed - 1, (int)(rng.NextUnitFloat() * placed))];
                    float gap = Mathf.Lerp(0.03f, 0.3f, rng.NextUnitFloat());
                    p = new Vector2(near.Position.x, near.Position.z) + dir * (near.Radius + r + gap);
                }
                else
                {
                    p = pond.Center + dir * (Mathf.Max(0f, reach - r) * Mathf.Sqrt(rng.NextUnitFloat()));
                }
                float yaw = rng.NextUnitFloat() * 360f;
                bool dark = rng.NextUnitFloat() < 0.5f;
                bool flower = rng.NextUnitFloat() < t.LilyFlowerChance;

                if ((p - pond.Center).magnitude + r > reach || Overlaps(into, start, p, r)) continue;
                float y = water + PadLift + placed * PadStep;
                into.Add(new MarshLilyPad(pondIndex, new Vector3(p.x, y, p.y), r, yaw, dark, flower));
                covered += Mathf.PI * r * r;
            }
        }

        private static bool Overlaps(List<MarshLilyPad> pads, int start, Vector2 p, float r)
        {
            for (int i = start; i < pads.Count; i++)
            {
                float dx = pads[i].Position.x - p.x;
                float dz = pads[i].Position.z - p.y;
                float least = pads[i].Radius + r;
                if (dx * dx + dz * dz < least * least) return true;
            }
            return false;
        }

        // ---------- Fireflies and gnats ----------

        private static List<MarshAmbientSpot> PlaceFireflies(MarshLayout layout, MarshAmbientTuning t)
        {
            var rng = Rng(layout, FireflySalt, 0);
            var spots = new List<MarshAmbientSpot>();
            foreach (MarshPond pond in layout.Ponds)
            {
                // Over the pond's margin, where the reeds would be.
                Vector2 p = pond.Center + RandomDir(rng) * (pond.Radius * 0.75f);
                spots.Add(Air(layout, p, t.FireflyHeight + rng.NextUnitFloat() * 0.4f));
            }
            foreach (MarshReedBed bed in layout.ReedBeds)
                spots.Add(Air(layout, bed.Center, t.FireflyHeight + 0.3f + rng.NextUnitFloat() * 0.4f));
            Shuffle(spots, rng);
            return spots;
        }

        private static List<MarshAmbientSpot> PlaceFlySwarms(MarshLayout layout, MarshAmbientTuning t)
        {
            var rng = Rng(layout, SwarmSalt, 0);
            var water = new List<MarshAmbientSpot>();
            for (int i = 0; i < layout.Ponds.Count; i++)
            {
                MarshPond pond = layout.Ponds[i];
                Vector2 p = pond.Center + RandomDir(rng) * (ShoreClearance(pond) * 0.85f);
                water.Add(Air(layout, p, t.FlySwarmHeight + (i % 3) * 0.3f));
            }
            Shuffle(water, rng);

            var reeds = new List<MarshAmbientSpot>();
            foreach (MarshReedBed bed in layout.ReedBeds)
            {
                Vector2 p = bed.Center + RandomDir(rng) * (bed.Radius + 0.5f);
                reeds.Add(Air(layout, p, t.FlySwarmHeight + rng.NextUnitFloat() * 0.6f));
            }
            Shuffle(reeds, rng);
            water.AddRange(reeds);
            return water;
        }

        // ---------- Glow ----------

        private static List<MarshGlowSpot> PlaceGlow(MarshLayout layout, MarshAmbientTuning t, Vector2 away)
        {
            var rng = Rng(layout, GlowSalt, 0);
            var spots = new List<MarshGlowSpot>();
            foreach (MarshObstacle o in layout.Obstacles)
            {
                if (o.Kind != MarshObstacleKind.Log) continue;
                float along = (rng.NextUnitFloat() - 0.5f) * o.Size * 0.6f;
                Vector2 p = o.Position + MarshLayoutQueries.LogAxis(o) * along;
                float top = MarshLayoutQueries.GroundAt(layout, o.Position) + MarshLayoutQueries.LogTop(o);
                spots.Add(new MarshGlowSpot(new Vector3(p.x, top, p.y), MarshGlowKind.Fungus));
            }
            foreach (MarshObstacle o in layout.Obstacles)
            {
                if (o.Kind != MarshObstacleKind.Rock) continue;
                // In the rock's shade, a little to one side.
                Vector2 side = new Vector2(-away.y, away.x) * ((rng.NextUnitFloat() - 0.5f) * o.Size * 0.6f);
                Vector2 p = o.Position + away * (o.Size * 0.5f + 0.3f) + side;
                if (InWater(layout, p, 0.3f)) continue;
                spots.Add(OnGround(layout, p, MarshGlowKind.Fungus));
            }
            for (int i = 0; i < layout.Ponds.Count; i++)
            {
                MarshPond pond = layout.Ponds[i];
                for (int k = 0; k < t.GlowClustersPerPond; k++)
                {
                    Vector2 p = pond.Center + RandomDir(rng) * (pond.OuterRadius + 1f);
                    if (!layout.PlayableBounds.Contains(p) || InWater(layout, p, 0.5f)) continue;
                    spots.Add(OnGround(layout, p, (i + k) % 2 == 0 ? MarshGlowKind.Fungus : MarshGlowKind.Bulb));
                }
            }
            return spots;
        }

        // ---------- Sunbeams ----------

        private static List<MarshAmbientSpot> PlaceSunbeams(MarshLayout layout, MarshAmbientTuning t, Vector2 away)
        {
            var rng = Rng(layout, BeamSalt, 0);
            var side = new Vector2(-away.y, away.x);
            var beams = new List<MarshAmbientSpot>();

            var beds = new List<int>(layout.ReedBeds.Count);
            for (int i = 0; i < layout.ReedBeds.Count; i++) beds.Add(i);
            beds.Sort((a, b) =>
            {
                int byRadius = layout.ReedBeds[b].Radius.CompareTo(layout.ReedBeds[a].Radius);
                return byRadius != 0 ? byRadius : a.CompareTo(b);
            });
            for (int i = 0; i < beds.Count && beams.Count < t.SunbeamCount; i++)
            {
                MarshReedBed bed = layout.ReedBeds[beds[i]];
                Vector2 p = bed.Center + away * (bed.Radius + t.SunbeamReedGap) + side * ((rng.NextUnitFloat() - 0.5f) * bed.Radius);
                beams.Add(OnGroundSpot(layout, p));
            }
            foreach (MarshObstacle o in layout.Obstacles)
            {
                if (beams.Count >= t.SunbeamCount) break;
                if (o.Kind != MarshObstacleKind.Rock) continue;
                beams.Add(OnGroundSpot(layout, o.Position + away * (o.Size * 0.5f + 0.4f)));
            }
            return beams;
        }

        private static List<MarshSunOccluder> SunOccluders(MarshLayout layout, MarshAmbientTuning t)
        {
            var list = new List<MarshSunOccluder>();
            foreach (MarshReedBed bed in layout.ReedBeds)
                list.Add(new MarshSunOccluder(bed.Center, bed.Radius, MarshLayoutQueries.GroundAt(layout, bed.Center) + t.ReedHeight));
            foreach (MarshObstacle o in layout.Obstacles)
            {
                float ground = MarshLayoutQueries.GroundAt(layout, o.Position);
                if (o.Kind == MarshObstacleKind.Rock)
                {
                    list.Add(new MarshSunOccluder(o.Position, o.Size * 0.5f, ground + MarshLayoutQueries.RockTop(o)));
                    continue;
                }
                // A log as three round stretches along its length.
                Vector2 axis = MarshLayoutQueries.LogAxis(o);
                float top = ground + MarshLayoutQueries.LogTop(o);
                float radius = o.Size / 6f + MarshLayoutQueries.LogThickness(o) * 0.5f;
                for (int k = -1; k <= 1; k++)
                    list.Add(new MarshSunOccluder(o.Position + axis * (k * o.Size / 3f), radius, top));
            }
            return list;
        }

        // ---------- Helpers ----------

        private static SeededNpcRandom Rng(MarshLayout layout, int salt, int index) =>
            new SeededNpcRandom(unchecked(layout.Seed * 31 + salt + index * 7919));

        private static Vector2 RandomDir(INpcRandom rng)
        {
            float a = rng.NextUnitFloat() * Mathf.PI * 2f;
            return new Vector2(Mathf.Cos(a), Mathf.Sin(a));
        }

        private static MarshAmbientSpot Air(MarshLayout layout, Vector2 p, float height)
        {
            Rect r = layout.PlayableBounds;
            p = new Vector2(Mathf.Clamp(p.x, r.xMin, r.xMax), Mathf.Clamp(p.y, r.yMin, r.yMax));
            float floor = MarshLayoutQueries.GroundAt(layout, p);
            // Over water the swarm hangs above the surface, not above the pond bed.
            for (int i = 0; i < layout.Ponds.Count; i++)
            {
                MarshPond pond = layout.Ponds[i];
                if ((p - pond.Center).sqrMagnitude <= pond.OuterRadius * pond.OuterRadius)
                    floor = Mathf.Max(floor, MarshLayoutQueries.WaterLevel(layout, pond));
            }
            return new MarshAmbientSpot(new Vector3(p.x, floor + height, p.y));
        }

        private static MarshAmbientSpot OnGroundSpot(MarshLayout layout, Vector2 p) =>
            new MarshAmbientSpot(new Vector3(p.x, MarshLayoutQueries.GroundAt(layout, p), p.y));

        private static MarshGlowSpot OnGround(MarshLayout layout, Vector2 p, MarshGlowKind kind) =>
            new MarshGlowSpot(new Vector3(p.x, MarshLayoutQueries.GroundAt(layout, p), p.y), kind);

        private static bool InWater(MarshLayout layout, Vector2 p, float margin)
        {
            foreach (MarshPond pond in layout.Ponds)
            {
                float reach = pond.OuterRadius + margin;
                if ((p - pond.Center).sqrMagnitude < reach * reach) return true;
            }
            return false;
        }

        private static void Shuffle<T>(List<T> list, INpcRandom rng)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int j = Mathf.Min(i, (int)(rng.NextUnitFloat() * (i + 1)));
                T swap = list[i];
                list[i] = list[j];
                list[j] = swap;
            }
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lengthSq = ab.sqrMagnitude;
            float s = lengthSq > 1e-8f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / lengthSq) : 0f;
            return (p - (a + ab * s)).magnitude;
        }

        private static Vector2 AwayFrom(Vector3 lightForward)
        {
            var flat = new Vector2(lightForward.x, lightForward.z);
            return flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector2.up;
        }
    }
}
