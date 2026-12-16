using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// How strongly a sunbeam shows. Beams need something to stream through: broken cloud, reeds or rocks between the
    /// beam and the sun, or the far treeline when the sun is low. A clear, open sky gives none, and an overcast sky
    /// hides the sun altogether. Plain maths, no allocation, safe to call every frame.
    /// </summary>
    public static class SunRayRules
    {
        /// <summary>0 in a clear sky, rising to 1 as the clouds break up the light.</summary>
        public static float CloudBreakup(float coverage, SunRayTuning t) =>
            Smooth(t.ClearSkyCover, t.ClearSkyCover + t.CloudRamp, coverage);

        /// <summary>1 while the sun shows, falling toward 0 as thick cloud closes over it.</summary>
        public static float SunThrough(float coverage, float opacity, SunRayTuning t) =>
            1f - Smooth(t.OvercastCover, 1f, coverage) * Mathf.Clamp01(opacity);

        /// <summary>
        /// 0 to 1: how much of the sunlight reaching <paramref name="foot"/> (world space) has just come through or past
        /// one of the <paramref name="occluders"/>. A ray toward the sun that crosses an occluder's footprint below its
        /// top counts fully; one that clears the top, or only grazes the side, counts less.
        /// </summary>
        public static float CanopyOcclusion(Vector3 foot, Vector3 towardSun, IReadOnlyList<MarshSunOccluder> occluders)
        {
            if (occluders == null || towardSun.y <= 0f) return 0f;
            var dir = new Vector2(towardSun.x, towardSun.z);
            float flat = dir.magnitude;
            // A sun almost straight overhead: only something right over the foot is in the way.
            float slope = flat > 1e-4f ? towardSun.y / flat : float.MaxValue;
            if (flat > 1e-4f) dir /= flat;
            var p = new Vector2(foot.x, foot.z);

            float best = 0f;
            for (int i = 0; i < occluders.Count; i++)
            {
                MarshSunOccluder o = occluders[i];
                if (o.Radius <= 0f) continue;
                Vector2 rel = o.Center - p;
                float along = flat > 1e-4f ? Vector2.Dot(rel, dir) : 0f;
                float across = flat > 1e-4f ? Mathf.Abs(rel.x * dir.y - rel.y * dir.x) : rel.magnitude;
                if (across >= o.Radius) continue;
                float half = Mathf.Sqrt(o.Radius * o.Radius - across * across);
                if (along + half <= 0f) continue; // behind the foot, away from the sun
                float enter = Mathf.Max(0f, along - half);
                float rayHeight = slope >= float.MaxValue ? (enter > 0f ? float.MaxValue : foot.y) : foot.y + enter * slope;
                float below = o.Top - foot.y;
                if (below <= 0f) continue;
                float cover = 1f - Smooth(o.Top - below * 0.4f, o.Top + below * 0.2f, rayHeight);
                cover *= Mathf.Clamp01((o.Radius - across) / (0.3f * o.Radius));
                if (cover > best) best = cover;
            }
            return best;
        }

        /// <summary>1 while the sun sits behind the far treeline, fading out over <paramref name="margin"/> degrees above it.</summary>
        public static float TreelineOcclusion(float sunElevationDegrees, float treelineTopDegrees, float margin)
        {
            if (sunElevationDegrees <= 0f || treelineTopDegrees <= 0f) return 0f;
            return 1f - Smooth(treelineTopDegrees, treelineTopDegrees + Mathf.Max(0.1f, margin), sunElevationDegrees);
        }

        /// <summary>
        /// The beam's strength, 0 to 1: the share of sun that gets through the clouds, times how much there is for it
        /// to stream through (broken cloud, or the <paramref name="canopy"/> and <paramref name="treeline"/> occlusion).
        /// </summary>
        public static float Intensity(float coverage, float opacity, float canopy, float treeline, SunRayTuning t)
        {
            float clouds = CloudBreakup(coverage, t) * t.CloudWeight;
            float through = Mathf.Clamp01(Mathf.Max(canopy, treeline)) * t.CanopyWeight;
            float something = 1f - (1f - Mathf.Clamp01(clouds)) * (1f - through);
            return Mathf.Clamp01(SunThrough(coverage, opacity, t) * something);
        }

        /// <summary>The unit direction a beam runs up toward the sun, never flatter than <paramref name="minElevation"/> degrees.</summary>
        public static Vector3 BeamAxis(Vector3 towardSun, float minElevation)
        {
            var flat = new Vector3(towardSun.x, 0f, towardSun.z);
            if (flat.sqrMagnitude < 1e-8f) return Vector3.up;
            flat.Normalize();
            float elevation = Mathf.Max(Mathf.Asin(Mathf.Clamp(towardSun.y, -1f, 1f)) * Mathf.Rad2Deg, minElevation);
            float e = Mathf.Min(elevation, 89.9f) * Mathf.Deg2Rad;
            return flat * Mathf.Cos(e) + Vector3.up * Mathf.Sin(e);
        }

        /// <summary>The highest treeline silhouette on the horizon, in degrees, or 0 when the horizon shows no trees.</summary>
        public static float TreelineTop(MarshSkySettings sky)
        {
            if (sky == null || !sky.horizonEnabled || sky.layers == null) return 0f;
            float top = 0f;
            for (int i = 0; i < sky.layers.Length; i++)
            {
                if (sky.layers[i].style == MarshSkySettings.HorizonStyle.Treeline) top = Mathf.Max(top, sky.layers[i].maxHeight);
            }
            return top;
        }

        private static float Smooth(float from, float to, float value)
        {
            float t = to > from ? Mathf.Clamp01((value - from) / (to - from)) : (value >= to ? 1f : 0f);
            return t * t * (3f - 2f * t);
        }
    }
}
