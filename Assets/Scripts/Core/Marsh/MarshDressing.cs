using System;
using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>What a piece of style B set dressing is.</summary>
    public enum MarshDressKind
    {
        /// <summary>A tall, dark reed blade: the framing foreground of the concepts.</summary>
        TallReed,
        /// <summary>A mid-height reed blade.</summary>
        Reed,
        /// <summary>A short grass blade.</summary>
        Grass,
        /// <summary>A small faceted stone.</summary>
        Pebble,
        /// <summary>A fallen twig or small branch.</summary>
        Twig,
        /// <summary>A dead leaf lying flat.</summary>
        Leaf,
        /// <summary>A small faceted lily pad in the shallows by the shore.</summary>
        ShorePad,
        /// <summary>A small glowing mushroom cluster.</summary>
        Mushroom,
    }

    /// <summary>One piece of set dressing. Plain data; the view turns these into a few batched meshes.</summary>
    public readonly struct MarshDressItem
    {
        public readonly MarshDressKind Kind;
        /// <summary>Where it stands: on the ground, or on the water for a pad.</summary>
        public readonly Vector3 Position;
        /// <summary>Height for blades, across for everything else, in metres.</summary>
        public readonly float Size;
        public readonly float Yaw;
        /// <summary>How far a blade's tip bends over (metres), or a flat piece's tilt (degrees).</summary>
        public readonly float Lean;
        /// <summary>0 to 1: sway phase for blades, shade for everything else.</summary>
        public readonly float Phase;

        public MarshDressItem(MarshDressKind kind, Vector3 position, float size, float yaw, float lean, float phase)
        {
            Kind = kind;
            Position = position;
            Size = size;
            Yaw = yaw;
            Lean = lean;
            Phase = phase;
        }
    }

    /// <summary>How thick the dressing is. Plain C# so tests can build one with <c>new</c>; distances in metres.</summary>
    public sealed class MarshDressingTuning
    {
        /// <summary>Reed clumps per metre of shoreline round every pond.</summary>
        public float ShoreClumpsPerMetre { get; set; } = 0.55f;
        /// <summary>How far past the shoreline the shore reeds reach (a little into the shallows too).</summary>
        public float ShoreBand { get; set; } = 2.6f;
        /// <summary>Small pads per metre of shoreline, in the open rim the big pads leave.</summary>
        public float ShorePadsPerMetre { get; set; } = 0.35f;
        /// <summary>The land is scattered on a jittered grid of this cell size.</summary>
        public float ScatterCell { get; set; } = 3f;
        /// <summary>No dressing this close to a player start, so a new life never begins blind.</summary>
        public float SpawnClearance { get; set; } = 2.5f;
        public float GrassChance { get; set; } = 0.75f;
        public float ReedClumpChance { get; set; } = 0.22f;
        public float PebbleChance { get; set; } = 0.18f;
        public float LitterChance { get; set; } = 0.35f;
        public float TwigChance { get; set; } = 0.12f;
        /// <summary>Mushroom clusters at each log, and the chance of one per reed bed.</summary>
        public float MushroomChance { get; set; } = 0.6f;
        /// <summary>Never more than this many items in all (a budget, so a huge map cannot run away).</summary>
        public int MaxItems { get; set; } = 26000;

        public MarshDressingTuning Sanitized()
        {
            var t = (MarshDressingTuning)MemberwiseClone();
            t.ShoreClumpsPerMetre = Mathf.Max(0f, ShoreClumpsPerMetre);
            t.ShoreBand = Mathf.Max(0f, ShoreBand);
            t.ShorePadsPerMetre = Mathf.Max(0f, ShorePadsPerMetre);
            t.ScatterCell = Mathf.Max(0.5f, ScatterCell);
            t.SpawnClearance = Mathf.Max(0f, SpawnClearance);
            t.GrassChance = Mathf.Clamp01(GrassChance);
            t.ReedClumpChance = Mathf.Clamp01(ReedClumpChance);
            t.PebbleChance = Mathf.Clamp01(PebbleChance);
            t.LitterChance = Mathf.Clamp01(LitterChance);
            t.TwigChance = Mathf.Clamp01(TwigChance);
            t.MushroomChance = Mathf.Clamp01(MushroomChance);
            t.MaxItems = Mathf.Max(0, MaxItems);
            return t;
        }
    }

    /// <summary>
    /// Style B's set dressing for one <see cref="MarshLayout"/>: dense reeds round the ponds, tall dark reeds framing the
    /// beds, grass tufts, pebbles, twigs, leaf litter, small pads in the shallows and mushroom clusters. Looks only: nothing
    /// here collides or feeds a rule, the layout hash does not cover it, and planning never changes the layout. Seeded
    /// from the layout, so every machine that builds the same marsh dresses it the same way.
    /// </summary>
    public static class MarshDressingPlanner
    {
        private const int ShoreSalt = 0x6D11;
        private const int PadSalt = 0x6E22;
        private const int LandSalt = 0x6F33;
        private const int BedSalt = 0x7044;
        private const int LogSalt = 0x7155;
        // Shore pads float a hair above the water and below the ambient pads' lift.
        private const float PadLift = 0.008f;

        public static List<MarshDressItem> Plan(MarshLayout layout, MarshDressingTuning tuning)
        {
            if (layout == null) throw new ArgumentNullException(nameof(layout));
            MarshDressingTuning t = (tuning ?? new MarshDressingTuning()).Sanitized();
            var items = new List<MarshDressItem>();
            for (int i = 0; i < layout.Ponds.Count; i++)
            {
                Shore(layout, i, t, items);
                ShorePads(layout, i, t, items);
            }
            for (int b = 0; b < layout.ReedBeds.Count; b++) BedFringe(layout, b, t, items);
            Logs(layout, t, items);
            Land(layout, t, items);
            // Clumps are kept clear by their centre; blades and litter that spread back towards a start are dropped here.
            items.RemoveAll(it => NearPlayerStart(layout, new Vector2(it.Position.x, it.Position.z), t.SpawnClearance * 0.7f));
            if (items.Count > t.MaxItems) items.RemoveRange(t.MaxItems, items.Count - t.MaxItems);
            return items;
        }

        /// <summary>Whether <paramref name="p"/> is inside any pond's shoreline.</summary>
        public static bool InAnyPond(MarshLayout layout, Vector2 p)
        {
            for (int i = 0; i < layout.Ponds.Count; i++)
            {
                MarshPond pond = layout.Ponds[i];
                if ((p - pond.Center).sqrMagnitude > pond.OuterRadius * pond.OuterRadius * 1.5f) continue;
                if (MarshLayoutQueries.InWater(pond, p)) return true;
            }
            return false;
        }

        /// <summary>Whether <paramref name="p"/> is within <paramref name="clearance"/> of a player start.</summary>
        public static bool NearPlayerStart(MarshLayout layout, Vector2 p, float clearance)
        {
            for (int i = 0; i < layout.PlayerSpawns.Count; i++)
                if ((layout.PlayerSpawns[i].Position - p).sqrMagnitude < clearance * clearance) return true;
            return false;
        }

        // ---------- Pond shores ----------

        private static void Shore(MarshLayout layout, int pondIndex, MarshDressingTuning t, List<MarshDressItem> into)
        {
            MarshPond pond = layout.Ponds[pondIndex];
            var rng = Rng(layout, ShoreSalt, pondIndex);
            int clumps = Mathf.RoundToInt(2f * Mathf.PI * pond.Radius * t.ShoreClumpsPerMetre);
            for (int c = 0; c < clumps; c++)
            {
                float a = (c + rng.NextUnitFloat() * 0.8f) / Mathf.Max(1, clumps) * Mathf.PI * 2f;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float shore = MarshLayoutQueries.ShoreDistance(pond, dir);
                float out01 = rng.NextUnitFloat();
                Vector2 centre = pond.Center + dir * (shore - 0.4f + out01 * t.ShoreBand);
                if (NearPlayerStart(layout, centre, t.SpawnClearance)) continue;
                // Tall dark reeds right at the water's edge, shorter ones further back.
                bool tall = out01 < 0.55f;
                int blades = 5 + (int)(rng.NextUnitFloat() * 7f);
                Clump(layout, rng, centre, 0.55f, blades, tall ? MarshDressKind.TallReed : MarshDressKind.Reed, into, allowShallows: true, pond: pond);
                if (rng.NextUnitFloat() < 0.6f)
                    Clump(layout, rng, centre + dir * 0.9f, 0.6f, 4 + (int)(rng.NextUnitFloat() * 5f), MarshDressKind.Grass, into);
            }
        }

        private static void ShorePads(MarshLayout layout, int pondIndex, MarshDressingTuning t, List<MarshDressItem> into)
        {
            MarshPond pond = layout.Ponds[pondIndex];
            var rng = Rng(layout, PadSalt, pondIndex);
            float water = MarshLayoutQueries.WaterLevel(layout, pond);
            int pads = Mathf.RoundToInt(2f * Mathf.PI * pond.Radius * t.ShorePadsPerMetre);
            int start = into.Count;
            for (int k = 0; k < pads; k++)
            {
                float a = rng.NextUnitFloat() * Mathf.PI * 2f;
                var dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float shore = MarshLayoutQueries.ShoreDistance(pond, dir);
                float size = 0.22f + rng.NextUnitFloat() * 0.35f;
                Vector2 p = pond.Center + dir * (shore - size - 0.15f - rng.NextUnitFloat() * 0.9f);
                float yaw = rng.NextUnitFloat() * 360f;
                float shade = rng.NextUnitFloat();
                if (!MarshLayoutQueries.InWater(pond, p) || Overlaps(into, start, p, size)) continue;
                into.Add(new MarshDressItem(MarshDressKind.ShorePad, new Vector3(p.x, water + PadLift, p.y), size, yaw, 0f, shade));
            }
        }

        private static bool Overlaps(List<MarshDressItem> items, int from, Vector2 p, float size)
        {
            for (int i = from; i < items.Count; i++)
            {
                if (items[i].Kind != MarshDressKind.ShorePad) continue;
                Vector2 q = new Vector2(items[i].Position.x, items[i].Position.z);
                float gap = items[i].Size + size;
                if ((q - p).sqrMagnitude < gap * gap) return true;
            }
            return false;
        }

        // ---------- Reed beds, logs ----------

        // A ring of tall reeds round each reed bed's edge, so the beds read as dense walls with a dark fringe.
        private static void BedFringe(MarshLayout layout, int bedIndex, MarshDressingTuning t, List<MarshDressItem> into)
        {
            MarshReedBed bed = layout.ReedBeds[bedIndex];
            var rng = Rng(layout, BedSalt, bedIndex);
            int clumps = Mathf.Max(3, Mathf.RoundToInt(2f * Mathf.PI * bed.Radius * 0.6f));
            for (int c = 0; c < clumps; c++)
            {
                float a = (c + rng.NextUnitFloat()) / clumps * Mathf.PI * 2f;
                Vector2 centre = bed.Center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (bed.Radius + 0.2f + rng.NextUnitFloat() * 0.9f);
                if (InAnyPond(layout, centre) || NearPlayerStart(layout, centre, t.SpawnClearance)) continue;
                Clump(layout, rng, centre, 0.5f, 4 + (int)(rng.NextUnitFloat() * 5f), MarshDressKind.TallReed, into);
                Clump(layout, rng, centre, 0.9f, 3 + (int)(rng.NextUnitFloat() * 4f), MarshDressKind.Grass, into);
            }
            if (rng.NextUnitFloat() < t.MushroomChance)
            {
                float a = rng.NextUnitFloat() * Mathf.PI * 2f;
                Vector2 p = bed.Center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (bed.Radius + 0.4f);
                if (!InAnyPond(layout, p)) Add(layout, into, MarshDressKind.Mushroom, p, 0.55f + rng.NextUnitFloat() * 0.4f, rng.NextUnitFloat() * 360f, 0f, rng.NextUnitFloat());
            }
        }

        // Leaf litter, twigs and a mushroom cluster round the fallen logs.
        private static void Logs(MarshLayout layout, MarshDressingTuning t, List<MarshDressItem> into)
        {
            for (int i = 0; i < layout.Obstacles.Count; i++)
            {
                MarshObstacle o = layout.Obstacles[i];
                var rng = Rng(layout, LogSalt, i);
                Vector2 axis = o.Kind == MarshObstacleKind.Log ? MarshLayoutQueries.LogAxis(o) : Vector2.right;
                var side = new Vector2(-axis.y, axis.x);
                float reach = o.Kind == MarshObstacleKind.Log ? o.Size * 0.5f : o.Size * 0.6f;
                float off = o.Kind == MarshObstacleKind.Log ? MarshLayoutQueries.LogThickness(o) * 0.5f + 0.25f : o.Size * 0.55f;
                for (int k = 0; k < 6; k++)
                {
                    float along = (rng.NextUnitFloat() * 2f - 1f) * reach;
                    float s = rng.NextUnitFloat() < 0.5f ? -1f : 1f;
                    Vector2 p = o.Position + axis * along + side * s * (off + rng.NextUnitFloat() * 0.8f);
                    if (InAnyPond(layout, p)) continue;
                    if (k < 4) Litter(layout, rng, p, into);
                    else Clump(layout, rng, p, 0.4f, 4, MarshDressKind.Grass, into);
                }
                if (o.Kind == MarshObstacleKind.Log && rng.NextUnitFloat() < t.MushroomChance)
                {
                    Vector2 p = o.Position + axis * ((rng.NextUnitFloat() * 2f - 1f) * reach * 0.8f) + side * (off - 0.05f);
                    if (!InAnyPond(layout, p)) Add(layout, into, MarshDressKind.Mushroom, p, 0.5f + rng.NextUnitFloat() * 0.5f, rng.NextUnitFloat() * 360f, 0f, rng.NextUnitFloat());
                }
            }
        }

        // ---------- Open ground ----------

        private static void Land(MarshLayout layout, MarshDressingTuning t, List<MarshDressItem> into)
        {
            Rect area = layout.PlayableBounds;
            int nx = Mathf.Max(1, Mathf.FloorToInt(area.width / t.ScatterCell));
            int ny = Mathf.Max(1, Mathf.FloorToInt(area.height / t.ScatterCell));
            var rng = Rng(layout, LandSalt, 0);
            for (int y = 0; y < ny; y++)
            for (int x = 0; x < nx; x++)
            {
                // Every cell draws the same number of values, so one cell's choices never shift another's.
                float jx = rng.NextUnitFloat(), jy = rng.NextUnitFloat();
                float roll = rng.NextUnitFloat(), roll2 = rng.NextUnitFloat(), roll3 = rng.NextUnitFloat();
                var cellRng = new SeededNpcRandom(unchecked(layout.Seed * 7919 + LandSalt + (y * nx + x) * 31));
                var p = new Vector2(area.xMin + (x + jx) * t.ScatterCell, area.yMin + (y + jy) * t.ScatterCell);
                if (InAnyPond(layout, p) || NearPlayerStart(layout, p, t.SpawnClearance)) continue;
                if (roll < t.GrassChance) Clump(layout, cellRng, p, 0.6f, 5 + (int)(cellRng.NextUnitFloat() * 6f), MarshDressKind.Grass, into);
                if (roll2 < t.ReedClumpChance)
                {
                    Vector2 q = p + new Vector2(cellRng.NextUnitFloat() - 0.5f, cellRng.NextUnitFloat() - 0.5f) * t.ScatterCell * 0.5f;
                    if (!InAnyPond(layout, q))
                        Clump(layout, cellRng, q, 0.5f, 4 + (int)(cellRng.NextUnitFloat() * 6f),
                            cellRng.NextUnitFloat() < 0.35f ? MarshDressKind.TallReed : MarshDressKind.Reed, into);
                }
                if (roll3 < t.LitterChance) Litter(layout, cellRng, p + new Vector2(0.7f, -0.4f), into);
                if (roll3 > 1f - t.PebbleChance)
                {
                    int n = 1 + (int)(cellRng.NextUnitFloat() * 3f);
                    for (int k = 0; k < n; k++)
                    {
                        Vector2 q = p + new Vector2(cellRng.NextUnitFloat() - 0.5f, cellRng.NextUnitFloat() - 0.5f) * 1.2f;
                        if (!InAnyPond(layout, q))
                            Add(layout, into, MarshDressKind.Pebble, q, 0.12f + cellRng.NextUnitFloat() * 0.28f, cellRng.NextUnitFloat() * 360f, 0f, cellRng.NextUnitFloat());
                    }
                }
                if (roll < t.TwigChance)
                {
                    Vector2 q = p + new Vector2(-0.6f, 0.5f);
                    if (!InAnyPond(layout, q))
                        Add(layout, into, MarshDressKind.Twig, q, 0.5f + cellRng.NextUnitFloat() * 0.9f, cellRng.NextUnitFloat() * 360f, cellRng.NextUnitFloat() * 8f, cellRng.NextUnitFloat());
                }
            }
        }

        // ---------- Helpers ----------

        private static void Litter(MarshLayout layout, SeededNpcRandom rng, Vector2 centre, List<MarshDressItem> into)
        {
            int n = 3 + (int)(rng.NextUnitFloat() * 5f);
            for (int k = 0; k < n; k++)
            {
                Vector2 p = centre + new Vector2(rng.NextUnitFloat() - 0.5f, rng.NextUnitFloat() - 0.5f) * 1.1f;
                if (InAnyPond(layout, p)) continue;
                Add(layout, into, MarshDressKind.Leaf, p, 0.07f + rng.NextUnitFloat() * 0.09f, rng.NextUnitFloat() * 360f, rng.NextUnitFloat() * 18f, rng.NextUnitFloat());
            }
        }

        // A clump of blades round centre. Land blades skip the water; shore reeds may stand in the shallows.
        private static void Clump(MarshLayout layout, SeededNpcRandom rng, Vector2 centre, float radius, int blades, MarshDressKind kind,
                                  List<MarshDressItem> into, bool allowShallows = false, MarshPond pond = null)
        {
            for (int k = 0; k < blades; k++)
            {
                float r = radius * Mathf.Sqrt(rng.NextUnitFloat());
                float a = rng.NextUnitFloat() * Mathf.PI * 2f;
                Vector2 p = centre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
                float middle = 1f - r / Mathf.Max(0.01f, radius);
                float u = rng.NextUnitFloat(), yaw = rng.NextUnitFloat() * 360f, bend = rng.NextUnitFloat(), phase = rng.NextUnitFloat();
                if (allowShallows && pond != null)
                {
                    // Only just into the water: a reed never stands out in open water.
                    if (MarshLayoutQueries.InWater(pond, p))
                    {
                        Vector2 d = p - pond.Center;
                        float shore = MarshLayoutQueries.ShoreDistance(pond, d.sqrMagnitude > 1e-6f ? d.normalized : Vector2.right);
                        if (d.magnitude < shore - 0.6f) continue;
                    }
                    else if (InAnyPond(layout, p)) continue;
                }
                else if (InAnyPond(layout, p)) continue;
                float height, lean;
                switch (kind)
                {
                    case MarshDressKind.TallReed:
                        height = Mathf.Lerp(2.0f, 3.4f, u) + middle * 0.8f;
                        lean = Mathf.Lerp(0.1f, 0.6f, bend);
                        break;
                    case MarshDressKind.Reed:
                        height = Mathf.Lerp(1.0f, 1.9f, u) + middle * 0.5f;
                        lean = Mathf.Lerp(0.08f, 0.4f, bend);
                        break;
                    default:
                        height = Mathf.Lerp(0.25f, 0.65f, u) + middle * 0.15f;
                        lean = Mathf.Lerp(0.05f, 0.22f, bend);
                        break;
                }
                Add(layout, into, kind, p, height, yaw, lean, phase);
            }
        }

        private static void Add(MarshLayout layout, List<MarshDressItem> into, MarshDressKind kind, Vector2 p, float size, float yaw, float lean, float phase)
        {
            if (!layout.Bounds.Contains(p)) return;
            float ground = MarshLayoutQueries.GroundAt(layout, p);
            into.Add(new MarshDressItem(kind, new Vector3(p.x, ground, p.y), size, yaw, lean, phase));
        }

        private static SeededNpcRandom Rng(MarshLayout layout, int salt, int index) =>
            new SeededNpcRandom(unchecked(layout.Seed * 92821 + salt * 131 + index * 7));
    }
}
