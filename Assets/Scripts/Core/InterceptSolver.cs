using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The maths of hunting by interception (real dragonflies fly to where the prey will be): where to meet a moving
    /// target, and which of several targets the hunter is looking at. Plain, so it can be tested without a scene.
    /// </summary>
    public static class InterceptSolver
    {
        // Distance is worth at most this many degrees, so the aim decides and distance only breaks near-ties.
        private const float DistanceShareDegrees = 1f;

        /// <summary>
        /// Where a chaser moving at <paramref name="chaserSpeed"/> meets a target moving at constant
        /// velocity. Solves |targetPos + v*t - chaserPos| = chaserSpeed * t for the smallest t > 0.
        /// </summary>
        public static InterceptSolution Solve(Vector3 chaserPos, float chaserSpeed, Vector3 targetPos, Vector3 targetVel)
        {
            Vector3 d = targetPos - chaserPos;
            float a = Vector3.Dot(targetVel, targetVel) - chaserSpeed * chaserSpeed;
            float b = 2f * Vector3.Dot(d, targetVel);
            float c = Vector3.Dot(d, d);
            if (c <= 0f) return new InterceptSolution(true, 0f, targetPos);

            float t;
            if (Mathf.Abs(a) < 0.0001f)
            {
                t = Mathf.Abs(b) > 0.0001f ? -c / b : -1f;
            }
            else
            {
                float disc = b * b - 4f * a * c;
                if (disc < 0f) return new InterceptSolution(false, 0f, targetPos);
                float sqrt = Mathf.Sqrt(disc);
                float t1 = (-b - sqrt) / (2f * a);
                float t2 = (-b + sqrt) / (2f * a);
                t = Mathf.Min(t1, t2);
                if (t < 0f) t = Mathf.Max(t1, t2);
            }

            return t > 0f
                ? new InterceptSolution(true, t, targetPos + targetVel * t)
                : new InterceptSolution(false, 0f, targetPos);
        }

        /// <summary>
        /// How strongly the hunter is looking at a target: lower is better, and positive infinity means outside the cone
        /// or out of range.
        /// </summary>
        public static float FocusScore(float angleDegrees, float distance, float coneDegrees, float range)
        {
            if (!(angleDegrees <= coneDegrees) || !(distance <= range)) return float.PositiveInfinity;
            float share = range > 0f ? Mathf.Clamp01(distance / range) : 0f;
            return angleDegrees + share * DistanceShareDegrees;
        }
    }
}
