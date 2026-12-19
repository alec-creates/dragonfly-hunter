using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>Where one foot is in its walk cycle, relative to its rest spot on the ground.</summary>
    public readonly struct CreatureFootStep
    {
        public CreatureFootStep(float forward, float lift, bool swinging, float phase)
        {
            Forward = forward;
            Lift = lift;
            Swinging = swinging;
            Phase = phase;
        }

        /// <summary>Offset along the creature's forward (+Z) axis, in leg-size units.</summary>
        public float Forward { get; }

        /// <summary>Height above the ground, in leg-size units (0 while the foot is planted).</summary>
        public float Lift { get; }

        /// <summary>True while the foot is in the air stepping forward; false while it is planted on the ground.</summary>
        public bool Swinging { get; }

        /// <summary>0 to 1 through the cycle: the first <see cref="CreatureWalkGait.SwingFraction"/> is the step.</summary>
        public float Phase { get; }
    }

    /// <summary>
    /// The creature editor's Walk clip for legs, as a pure function of time: each foot lifts, steps forward along the
    /// body's +Z axis and plants, then stays planted on the ground while the body travels over it (in the editor the
    /// body walks on the spot, so a planted foot drifts back under it at ground level). Never sideways: a step only ever
    /// moves along +Z and up. Mirrored twins are half a cycle apart, and so are neighbouring leg pairs from front to back,
    /// so a six-legged creature walks in the alternating tripod gait of a real insect (front-left, middle-right and
    /// back-left step together, then the other three).
    /// </summary>
    public static class CreatureWalkGait
    {
        /// <summary>Full step cycles per second for each foot (two steps per cycle across a pair).</summary>
        public const float CyclesPerSecond = CreatureAnimationPose.WalkStepsPerSecond * 0.5f;
        /// <summary>Share of the cycle spent in the air.</summary>
        public const float SwingFraction = 0.5f;
        /// <summary>Front-to-back length of one step, in leg-size units.</summary>
        public const float StrideLength = 0.36f;
        /// <summary>Highest a stepping foot lifts, in leg-size units.</summary>
        public const float LiftHeight = 0.14f;

        /// <summary>
        /// The cycle position (0..1) of a foot <paramref name="time"/> seconds into the walk. <paramref name="pairRank"/>
        /// counts leg pairs from the front (0) to the back; odd ranks and the reflected copy of a pair
        /// (<paramref name="mirrorCopy"/>) are each half a cycle out of step.
        /// </summary>
        public static float Phase(float time, int pairRank, bool mirrorCopy)
        {
            float t = float.IsNaN(time) || float.IsInfinity(time) ? 0f : Mathf.Max(0f, time);
            float offset = (Mathf.Abs(pairRank) % 2 == 1 ? 0.5f : 0f) + (mirrorCopy ? 0.5f : 0f);
            return Mathf.Repeat(t * CyclesPerSecond + offset, 1f);
        }

        /// <summary>Where a foot is <paramref name="time"/> seconds into the walk (see <see cref="Phase"/>).</summary>
        public static CreatureFootStep Foot(float time, int pairRank, bool mirrorCopy)
        {
            float p = Phase(time, pairRank, mirrorCopy);
            float half = StrideLength * 0.5f;
            if (p < SwingFraction)
            {
                float u = p / SwingFraction;
                float eased = u * u * (3f - 2f * u);
                return new CreatureFootStep(Mathf.Lerp(-half, half, eased), Mathf.Sin(u * Mathf.PI) * LiftHeight, true, p);
            }
            float s = (p - SwingFraction) / (1f - SwingFraction);
            return new CreatureFootStep(Mathf.Lerp(half, -half, s), 0f, false, p);
        }

        /// <summary>
        /// Ranks legs into front-to-back pairs from their spine positions (<paramref name="spineTs"/>, 0 tail to 1 head):
        /// the frontmost leg gets 0. Legs within <paramref name="sameRow"/> of each other share a rank. Writes one rank
        /// per input into <paramref name="ranks"/>.
        /// </summary>
        public static void RankFrontToBack(IReadOnlyList<float> spineTs, List<int> ranks, float sameRow = 0.02f)
        {
            ranks.Clear();
            if (spineTs == null) return;
            var order = new List<int>(spineTs.Count);
            for (int i = 0; i < spineTs.Count; i++)
            {
                order.Add(i);
                ranks.Add(0);
            }
            order.Sort((a, b) => spineTs[b].CompareTo(spineTs[a]));
            int rank = -1;
            float last = float.PositiveInfinity;
            for (int k = 0; k < order.Count; k++)
            {
                float t = spineTs[order[k]];
                if (rank < 0 || last - t > sameRow) rank++;
                last = t;
                ranks[order[k]] = rank;
            }
        }
    }
}
