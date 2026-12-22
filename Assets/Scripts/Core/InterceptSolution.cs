using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The answer to "where do I meet it?": whether the chaser can reach the target at all, how long the flight takes and
    /// where the two meet. With no intercept the point is the target's current position, so there is always something to
    /// aim at.
    /// </summary>
    public readonly struct InterceptSolution
    {
        public readonly bool Exists;
        public readonly float Time;
        public readonly Vector3 Point;

        public InterceptSolution(bool exists, float time, Vector3 point)
        {
            Exists = exists;
            Time = time;
            Point = point;
        }
    }
}
