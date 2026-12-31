using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>How far a flying body leans for the way it is moving. Degrees in Unity's sense: positive pitch is nose down, positive roll is left wing down.</summary>
    public static class BodyLean
    {
        /// <summary>Turn rate, in degrees per second, that brings the full bank.</summary>
        public const float FullTurnRate = 220f;

        /// <summary>Roll into a turn: a right turn (positive rate) drops the right wing.</summary>
        public static float Bank(float turnDegreesPerSecond, float maxDegrees) =>
            -Mathf.Clamp(turnDegreesPerSecond / FullTurnRate, -1f, 1f) * Mathf.Abs(maxDegrees);

        /// <summary>Nose up in a climb and down in a dive, by how steep the path is; nothing while hanging still.</summary>
        public static float Pitch(float speed, float climb, float maxDegrees)
        {
            const float SteadySpeed = 2f;
            if (!(speed > 0.01f)) return 0f;
            float steepness = Mathf.Clamp(climb / speed, -1f, 1f) * Mathf.Clamp01(speed / SteadySpeed);
            return -steepness * Mathf.Abs(maxDegrees);
        }
    }
}
