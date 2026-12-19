using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Places a marsh's extraction zones from its layout alone, so every machine that builds the same seed puts them in the
    /// same spots: one ground <see cref="ExtractionZoneKind.Burrow"/> and two <see cref="ExtractionZoneKind.Canopy"/> perches,
    /// on dry land clear of hazard plants, as far from the player starts and from each other as the marsh allows, so
    /// getting out is a trip worth planning. Plain C#.
    /// </summary>
    public static class ExtractionSitePlanner
    {
        public const int CanopyCount = 2;
        public const float BurrowRadius = 4f;
        public const float CanopyRadius = 3.5f;
        /// <summary>Perch height over the ground; also kept under <see cref="MaxCanopyY"/> so the moth can reach it.</summary>
        public const float CanopyHeight = 8.5f;
        public const float MaxCanopyY = 10.5f;
        public const float MinCanopyHeight = 4f;

        private const int Candidates = 64;
        private const float EdgeMargin = 10f;
        private const float WaterKeepOff = 4f;
        private const float HazardKeepOff = 8f;
        private const int Salt = 0x5E7A1;

        /// <summary>The zones for <paramref name="layout"/>: the burrow first, then the perches.</summary>
        public static List<ExtractionSite> Plan(MarshLayout layout)
        {
            var sites = new List<ExtractionSite>(1 + CanopyCount);
            if (layout == null) return sites;

            var random = new System.Random(unchecked(layout.Seed * 7919 + Salt));
            Rect area = Shrink(layout.PlayableBounds, EdgeMargin);
            var candidates = new List<Vector2>(Candidates);
            for (int i = 0; i < Candidates; i++)
            {
                var point = new Vector2(
                    area.xMin + (float)random.NextDouble() * area.width,
                    area.yMin + (float)random.NextDouble() * area.height);
                if (IsDry(layout, point) && !MarshLayoutQueries.NearHazard(layout, point, HazardKeepOff)) candidates.Add(point);
            }

            var chosen = new List<Vector2>(1 + CanopyCount);
            for (int i = 0; i < 1 + CanopyCount; i++)
            {
                Vector2 point = PickFurthest(layout, candidates, chosen, area);
                chosen.Add(point);
                candidates.Remove(point);
                float ground = MarshLayoutQueries.GroundAt(layout, point);
                if (i == 0)
                {
                    sites.Add(new ExtractionSite(ExtractionZoneKind.Burrow, new Vector3(point.x, ground, point.y), BurrowRadius));
                }
                else
                {
                    float y = Mathf.Max(ground + MinCanopyHeight, Mathf.Min(ground + CanopyHeight, MaxCanopyY));
                    sites.Add(new ExtractionSite(ExtractionZoneKind.Canopy, new Vector3(point.x, y, point.y), CanopyRadius));
                }
            }
            return sites;
        }

        // Highest score wins: the distance to the nearest player start or zone already placed. Ties keep the earlier
        // candidate, so the pick depends only on the seed.
        private static Vector2 PickFurthest(MarshLayout layout, List<Vector2> candidates, List<Vector2> chosen, Rect area)
        {
            if (candidates.Count == 0) return area.center;
            Vector2 best = candidates[0];
            float bestScore = float.MinValue;
            for (int i = 0; i < candidates.Count; i++)
            {
                Vector2 c = candidates[i];
                float score = float.MaxValue;
                for (int s = 0; s < layout.PlayerSpawns.Count; s++)
                    score = Mathf.Min(score, Vector2.Distance(c, layout.PlayerSpawns[s].Position));
                for (int s = 0; s < chosen.Count; s++)
                    score = Mathf.Min(score, Vector2.Distance(c, chosen[s]));
                if (score > bestScore)
                {
                    bestScore = score;
                    best = c;
                }
            }
            return best;
        }

        private static bool IsDry(MarshLayout layout, Vector2 point)
        {
            for (int i = 0; i < layout.Ponds.Count; i++)
            {
                MarshPond pond = layout.Ponds[i];
                if ((point - pond.Center).sqrMagnitude < (pond.OuterRadius + WaterKeepOff) * (pond.OuterRadius + WaterKeepOff)) return false;
            }
            return true;
        }

        private static Rect Shrink(Rect rect, float margin)
        {
            float m = Mathf.Min(margin, Mathf.Min(rect.width, rect.height) * 0.25f);
            return new Rect(rect.xMin + m, rect.yMin + m, rect.width - m * 2f, rect.height - m * 2f);
        }
    }
}
