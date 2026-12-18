using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The inverse of <see cref="CreatureBodyMeshBuilder.EvaluateSurface"/>: turns a point on (or near) a creature's body,
    /// in body space, into the spine position (0 tail tip, 1 head tip) and the angle round the cross-section (0 top,
    /// 90 right, 180 underneath, 270 left) that a <see cref="PartAttachment"/> stores. The creature editor uses it to drop
    /// a part where the mouse ray hits the faceted body. A surface point maps back to exactly the (t, angle) it came from.
    /// </summary>
    public static class CreatureSurfaceLocator
    {
        /// <summary>How many spans the spine is cut into when searching for the cross-section through the point.</summary>
        public const int SearchSteps = 96;
        private const int BisectSteps = 28;

        /// <summary>
        /// Finds the cross-section whose plane passes through <paramref name="bodyPoint"/> and lies closest to the body
        /// surface there, then the angle of the point inside that ellipse. A point past either tip snaps to that tip.
        /// False (and t 0.5, angle 0) for a missing or invalid spine or a non-finite point.
        /// </summary>
        public static bool TryLocate(BodySpine spine, Vector3 bodyPoint, out float spineT, out float angleDeg)
        {
            spineT = 0.5f;
            angleDeg = 0f;
            if (spine == null || !spine.IsValid || !IsFinite(bodyPoint)) return false;

            float bestT = 0f;
            float bestScore = float.PositiveInfinity;
            Consider(spine, bodyPoint, 0f, true, ref bestT, ref bestScore);
            Consider(spine, bodyPoint, 1f, true, ref bestT, ref bestScore);

            // Along the spine the point's offset ahead of each cross-section goes from positive (tail) to negative (head);
            // every sign change is a cross-section plane through the point.
            float previousT = 0f;
            float previous = Ahead(spine, bodyPoint, 0f);
            for (int i = 1; i <= SearchSteps; i++)
            {
                float t = (float)i / SearchSteps;
                float ahead = Ahead(spine, bodyPoint, t);
                if (previous == 0f || previous > 0f != ahead > 0f)
                    Consider(spine, bodyPoint, Bisect(spine, bodyPoint, previousT, t, previous), false, ref bestT, ref bestScore);
                previousT = t;
                previous = ahead;
            }

            spineT = bestT;
            angleDeg = AngleAt(spine.Sample(bestT), bodyPoint);
            return true;
        }

        /// <summary>The angle round the cross-section <paramref name="sample"/> at which <paramref name="point"/> sits, in [0, 360).</summary>
        public static float AngleAt(in BodySpineSample sample, Vector3 point)
        {
            Vector3 offset = point - sample.Center;
            float up = Vector3.Dot(offset, sample.Up) / sample.RadiusY;
            float right = Vector3.Dot(offset, sample.Right) / sample.RadiusX;
            if (up * up + right * right < 1e-12f) return 0f;
            float angle = Mathf.Atan2(right, up) * Mathf.Rad2Deg;
            angle = Mathf.Repeat(angle, 360f);
            return angle >= 360f ? 0f : angle;
        }

        // Scores a candidate cross-section: how far the point is from that ellipse's rim, plus (for the tips) how far it
        // sits off the cross-section's plane. Lower is better.
        private static void Consider(BodySpine spine, Vector3 point, float t, bool tip, ref float bestT, ref float bestScore)
        {
            BodySpineSample s = spine.Sample(t);
            Vector3 offset = point - s.Center;
            float up = Vector3.Dot(offset, s.Up) / s.RadiusY;
            float right = Vector3.Dot(offset, s.Right) / s.RadiusX;
            float rim = Mathf.Abs(Mathf.Sqrt(up * up + right * right) - 1f) * Mathf.Min(s.RadiusX, s.RadiusY);
            float score = rim + (tip ? Mathf.Abs(Vector3.Dot(offset, s.Tangent)) : 0f);
            if (score < bestScore)
            {
                bestScore = score;
                bestT = t;
            }
        }

        private static float Bisect(BodySpine spine, Vector3 point, float low, float high, float lowValue)
        {
            if (lowValue == 0f) return low;
            bool lowPositive = lowValue > 0f;
            for (int i = 0; i < BisectSteps; i++)
            {
                float mid = (low + high) * 0.5f;
                float value = Ahead(spine, point, mid);
                if (value == 0f) return mid;
                if (value > 0f == lowPositive) low = mid;
                else high = mid;
            }
            return (low + high) * 0.5f;
        }

        private static float Ahead(BodySpine spine, Vector3 point, float t)
        {
            BodySpineSample s = spine.Sample(t);
            return Vector3.Dot(point - s.Center, s.Tangent);
        }

        private static bool IsFinite(Vector3 v) =>
            !float.IsNaN(v.x) && !float.IsNaN(v.y) && !float.IsNaN(v.z) &&
            !float.IsInfinity(v.x) && !float.IsInfinity(v.y) && !float.IsInfinity(v.z);
    }
}
