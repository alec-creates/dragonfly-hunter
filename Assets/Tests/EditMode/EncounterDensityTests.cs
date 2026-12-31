using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    /// <summary>
    /// How often a lone flying player meets something, estimated from the generated layout, the MarshRun scene's spawn counts
    /// and the dragonfly's cruise. Bugs are placed by the spawners' own rules and held still; an encounter is one coming
    /// within <see cref="NoticeRadius"/>. The player crosses the marsh between random points and eats half the prey it meets.
    /// </summary>
    public class EncounterDensityTests
    {
        private const float CruiseSpeed = 9f;
        private const float NoticeRadius = 12f;
        private const float FlightSeconds = 300f;
        private const float Dt = 0.1f;
        private const float RefillSeconds = 0.5f;
        // Scene and settings values: the fly areas, regrowth after 60 to 120 s, and one player's NPC plan
        // (10 moths, 5 rivals, 4 mantises).
        private static readonly float[] FlyAreaZ = { -65f, -10f, 45f };
        private const float FlyAreaHalfX = 32f;
        private const float FlyAreaHalfZ = 25f;
        private const float MinRegrowSeconds = 60f;
        private const float MaxRegrowSeconds = 120f;
        private const float MothRespawnSeconds = 4f;
        private const int Moths = 10;
        private const int Hunters = 9;

        private static readonly int[] Seeds = { 3, 11, 42, 77, 1337, 2024, 4096, 20261, 98765, 314159 };

        private struct Bug
        {
            public Vector2 At;
            public bool IsFly;
            public bool Near;
            public float BackAt;
        }

        [Test]
        public void AFlyingPlayerMeetsSomethingEveryFewSeconds()
        {
            var gaps = new List<float>();
            foreach (int seed in Seeds) Fly(seed, true, gaps);
            gaps.Sort();
            float sum = 0f;
            foreach (float gap in gaps) sum += gap;
            Assert.LessOrEqual(sum / gaps.Count, 3f, "average seconds between encounters");
            Assert.LessOrEqual(gaps[(int)(gaps.Count * 0.9f)], 6f, "nine in ten");
            Assert.LessOrEqual(gaps[(int)(gaps.Count * 0.99f)], 12f, "ninety-nine in a hundred");
        }

        [Test]
        public void RefillingAheadCutsTheTimeSpentInLongEmptyStretches()
        {
            var with = new List<float>();
            var without = new List<float>();
            foreach (int seed in Seeds)
            {
                Fly(seed, true, with);
                Fly(seed, false, without);
            }
            Assert.Less(LongShare(with), LongShare(without) * 0.7f);
        }

        /// <summary>Share of the flight spent in gaps longer than 8 seconds.</summary>
        private static float LongShare(List<float> gaps)
        {
            float all = 0f, empty = 0f;
            foreach (float gap in gaps)
            {
                all += gap;
                if (gap > 8f) empty += gap;
            }
            return empty / all;
        }

        private static void Fly(int seed, bool refill, List<float> gaps)
        {
            MarshLayout layout = MarshGenerator.Generate(seed, new MarshGenTuning());
            var hotspots = new List<Vector2>();
            MarshHotspots.Collect(layout, hotspots);
            var random = new SeededNpcRandom(seed);
            Rect marsh = layout.PlayableBounds;
            var prey = new List<Bug>();
            foreach (float z in FlyAreaZ) PlaceFlies(z, hotspots, random, prey);
            for (int i = 0; i < Moths; i++) prey.Add(new Bug { At = NpcSpot(layout, hotspots, i, random) });
            var hunters = new List<Bug>();
            for (int i = 0; i < Hunters; i++) hunters.Add(new Bug { At = NpcSpot(layout, hotspots, i, random) });
            float regrowRate = PreySupply.RegrowRate(1, (MinRegrowSeconds + MaxRegrowSeconds) * 0.5f);

            Vector2 at = InRect(marsh, random);
            Vector2 goal = InRect(marsh, random);
            float quiet = 0f, nextRefill = 0f;
            for (float now = 0f; now < FlightSeconds; now += Dt)
            {
                while ((goal - at).sqrMagnitude < 4f) goal = InRect(marsh, random);
                Vector2 heading = (goal - at).normalized;
                at += heading * CruiseSpeed * Dt;
                quiet += Dt;

                bool met = false;
                for (int i = 0; i < hunters.Count; i++)
                {
                    Bug h = hunters[i];
                    met |= Enters(ref h, at);
                    hunters[i] = h;
                }
                for (int i = 0; i < prey.Count; i++)
                {
                    Bug p = prey[i];
                    if (p.BackAt > now) continue;
                    if (Enters(ref p, at))
                    {
                        met = true;
                        if (random.NextUnitFloat() < 0.5f)
                        {
                            float regrow = Mathf.Lerp(MinRegrowSeconds, MaxRegrowSeconds, random.NextUnitFloat()) / regrowRate;
                            p.BackAt = now + (p.IsFly ? regrow : MothRespawnSeconds);
                            p.Near = false;
                            if (!p.IsFly) p.At = NpcSpot(layout, hotspots, i, random);
                        }
                    }
                    prey[i] = p;
                }
                if (met)
                {
                    gaps.Add(quiet);
                    quiet = 0f;
                }

                if (!refill || now < nextRefill) continue;
                nextRefill = now + RefillSeconds;
                Refill(prey, at, heading, marsh, now, random);
            }
        }

        private static bool Enters(ref Bug bug, Vector2 player)
        {
            bool near = (bug.At - player).sqrMagnitude < NoticeRadius * NoticeRadius;
            bool entered = near && !bug.Near;
            bug.Near = near;
            return entered;
        }

        private static void Refill(List<Bug> prey, Vector2 at, Vector2 heading, Rect marsh, float now, SeededNpcRandom random)
        {
            Vector2 stretch = PreyRefill.StretchAhead(at, heading, marsh);
            int donor = -1;
            float farthest = PreyRefill.DonorDistance;
            for (int i = 0; i < prey.Count; i++)
            {
                if (prey[i].BackAt > now) continue;
                if (PreyRefill.Counts(prey[i].At, stretch)) return;
                float distance = Vector2.Distance(prey[i].At, at);
                if (!prey[i].IsFly || distance <= farthest) continue;
                farthest = distance;
                donor = i;
            }
            if (donor < 0 || !PreyRefill.TryPoint(at, heading, marsh, random.NextUnitFloat(), random.NextUnitFloat(), out Vector2 spot)) return;
            prey[donor] = new Bug { At = spot, IsFly = true };
        }

        private static void PlaceFlies(float areaZ, List<Vector2> hotspots, SeededNpcRandom random, List<Bug> into)
        {
            var area = new Rect(-FlyAreaHalfX, areaZ - FlyAreaHalfZ, FlyAreaHalfX * 2f, FlyAreaHalfZ * 2f);
            var here = new List<Vector2>();
            foreach (Vector2 spot in hotspots)
                if (area.Contains(spot)) here.Add(spot);
            for (int i = 0; i < PreySupply.FliesPerArea(1); i++)
            {
                Vector2 at = MarshHotspots.GoesToHotspot(random.NextUnitFloat(), here.Count)
                    ? MarshHotspots.PointNear(here[i % here.Count], random.NextUnitFloat(), random.NextUnitFloat(), area)
                    : InRect(area, random);
                into.Add(new Bug { At = at, IsFly = true });
            }
        }

        private static Vector2 NpcSpot(MarshLayout layout, List<Vector2> hotspots, int turn, SeededNpcRandom random)
        {
            float u = random.NextUnitFloat();
            float v = random.NextUnitFloat();
            if (MarshHotspots.GoesToHotspot(random.NextUnitFloat(), hotspots.Count))
                return MarshHotspots.PointNear(hotspots[turn % hotspots.Count], u, v, layout.PlayableBounds);
            return MarshLayoutQueries.PointInZone(layout.NpcSpawnZones[turn % layout.NpcSpawnZones.Count], u, v);
        }

        private static Vector2 InRect(Rect rect, SeededNpcRandom random) =>
            new Vector2(rect.xMin + random.NextUnitFloat() * rect.width, rect.yMin + random.NextUnitFloat() * rect.height);
    }
}
