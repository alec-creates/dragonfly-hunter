using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Where a juvenile's food appears during the feeding frenzy: in small clusters on a ring round the juvenile, close
    /// enough that the next bite is always a few seconds away but never on top of it, and kept inside the habitat's box.
    /// Food that has drifted out past <see cref="IsStranded"/> is moved back to a fresh cluster, so the stage never turns
    /// into wandering an empty pond. All positions are on the ground plane (x is world X, y is world Z). Maths only; the
    /// pond and reed spawners feed it random numbers in [0, 1).
    /// </summary>
    public static class FeedingFrenzyPlacement
    {
        /// <summary>A cluster centre on the ring between <paramref name="minDistance"/> and <paramref name="maxDistance"/> from the juvenile.</summary>
        public static Vector2 ClusterCentre(Vector2 juvenile, float minDistance, float maxDistance, float angle01, float distance01)
        {
            float min = Mathf.Max(0f, minDistance);
            float max = Mathf.Max(min, maxDistance);
            float angle = Mathf.Repeat(angle01, 1f) * Mathf.PI * 2f;
            float distance = Mathf.Lerp(min, max, Mathf.Clamp01(distance01));
            return juvenile + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
        }

        /// <summary>One member of a cluster: uniform over a disc of <paramref name="spread"/> round its centre.</summary>
        public static Vector2 Member(Vector2 clusterCentre, float spread, float u, float v)
        {
            float r = Mathf.Max(0f, spread) * Mathf.Sqrt(Mathf.Clamp01(u));
            float a = Mathf.Repeat(v, 1f) * Mathf.PI * 2f;
            return clusterCentre + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r;
        }

        /// <summary><paramref name="point"/> held inside the box of <paramref name="halfSize"/> round <paramref name="boxCentre"/>.</summary>
        public static Vector2 ClampToBox(Vector2 point, Vector2 boxCentre, Vector2 halfSize)
        {
            float hx = Mathf.Max(0f, halfSize.x);
            float hy = Mathf.Max(0f, halfSize.y);
            return new Vector2(
                Mathf.Clamp(point.x, boxCentre.x - hx, boxCentre.x + hx),
                Mathf.Clamp(point.y, boxCentre.y - hy, boxCentre.y + hy));
        }

        /// <summary>True when food is so far from the juvenile it no longer helps the frenzy and should be moved closer.</summary>
        public static bool IsStranded(Vector2 food, Vector2 juvenile, float leash) =>
            leash > 0f && (food - juvenile).sqrMagnitude > leash * leash;
    }
}
