using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>How long a mantis's steps are: short when it creeps, long at a sprint, and longer for a bigger body.</summary>
    public static class MantisStride
    {
        private const float CreepSpeed = 1f;
        private const float CreepStride = 0.4f;
        private const float SprintSpeed = 8f;
        private const float SprintStride = 1.05f;

        /// <summary>Metres to one full cycle of the gait.</summary>
        /// <param name="bodyScale">The body's size next to a newly molted adult.</param>
        public static float Length(float speed, float bodyScale) =>
            Mathf.Lerp(CreepStride, SprintStride, Mathf.InverseLerp(CreepSpeed, SprintSpeed, speed)) * Mathf.Max(0.01f, bodyScale);
    }
}
