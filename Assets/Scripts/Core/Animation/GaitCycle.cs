using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The insect walk: the alternating tripod. The front and hind leg of one side step together with the middle leg of the
    /// other, so three feet are always down. A mantis holds its front pair up to hunt, which leaves the same pattern on four
    /// legs. The cycle advances with distance walked, not time, so planted feet do not slide.
    /// </summary>
    public struct GaitCycle
    {
        /// <summary>Share of a step a foot spends on the ground.</summary>
        public const float StanceShare = 0.6f;

        /// <summary>0 to 1 through the step of the first tripod.</summary>
        public float Phase { get; private set; }

        /// <summary>Walks <paramref name="distance"/> metres with <paramref name="stride"/> metres to a full cycle.</summary>
        public void Advance(float distance, float stride)
        {
            if (!(distance > 0f) || !(stride > 0f)) return;
            Phase = Mathf.Repeat(Phase + distance / stride, 1f);
        }

        /// <param name="row">0 front, 1 middle, 2 hind.</param>
        public float LegPhase(int row, bool left) => Mathf.Repeat(Phase + (((row & 1) == 0) == left ? 0f : 0.5f), 1f);

        /// <summary>True while the foot is planted.</summary>
        public static bool IsPlanted(float legPhase) => legPhase < StanceShare;

        /// <summary>Where the foot is along its stride: 1 fully forward, -1 fully back. It drifts back while planted and swings forward in the air.</summary>
        public static float Reach(float legPhase)
        {
            if (IsPlanted(legPhase)) return 1f - 2f * legPhase / StanceShare;
            return -Mathf.Cos((legPhase - StanceShare) / (1f - StanceShare) * Mathf.PI);
        }

        /// <summary>How high the foot is lifted, 0 planted to 1 at the top of its swing.</summary>
        public static float Lift(float legPhase) =>
            IsPlanted(legPhase) ? 0f : Mathf.Sin((legPhase - StanceShare) / (1f - StanceShare) * Mathf.PI);
    }
}
