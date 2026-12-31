using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// How a body's shown size follows its growth stage. The first size is taken at once, since a body seen for the first
    /// time is already grown; so is a smaller one, which is a new life in the same body. A bigger one swells in.
    /// </summary>
    public sealed class GrowthSwell
    {
        public const float ScalePerSecond = 0.06f;

        private bool sized;

        /// <summary>The scale to show now; 1 before the first step.</summary>
        public float Scale { get; private set; } = 1f;

        /// <summary>True while a step toward <paramref name="target"/> would change nothing.</summary>
        public bool IsAt(float target) => sized && Mathf.Approximately(Scale, target);

        public void Step(float target, float deltaTime)
        {
            bool atOnce = !sized || target < Scale;
            sized = true;
            Scale = atOnce ? target : Mathf.MoveTowards(Scale, target, ScalePerSecond * Mathf.Max(0f, deltaTime));
        }

        /// <summary>The body went out of sight: the next size is a first one again.</summary>
        public void Restart() => sized = false;
    }
}
