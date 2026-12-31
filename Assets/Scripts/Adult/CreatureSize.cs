using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// A played adult's size for its follow camera: the species model's measured body length
    /// (<see cref="CreatureMeasure"/>), how far the bug has grown past it (<see cref="LifeGrowth"/>), and the camera scale
    /// that follows (<see cref="CreatureFraming"/>). The model is measured once and cached; whatever changes the body calls
    /// <see cref="Invalidate(GameObject)"/>. A body with no meshes yet (a model built after spawn) is measured again a
    /// little later instead of caching zero.
    /// </summary>
    public sealed class CreatureSize : MonoBehaviour
    {
        private const float RetrySeconds = 0.5f;
        private static readonly List<MeshFilter> Buffer = new List<MeshFilter>();

        private LifeGrowth growth;
        private float speciesLength;
        private float retryAt;
        private float growthRetryAt;

        /// <summary>
        /// A passing scale on the bug's root (the molt's pop) that is not its real size: measuring divides it out, or a body
        /// measured mid-pop would keep the camera too close until the next measurement. 1 when nothing is scaling it.
        /// </summary>
        public float PassingScale { get; set; } = 1f;

        /// <summary>The species model's body length, in metres, before any growth; 0 while it cannot be measured.</summary>
        public float SpeciesLength
        {
            get
            {
                if (speciesLength <= 0f && Time.unscaledTime >= retryAt)
                {
                    growthRetryAt = 0f; // A length divided by a stale growth would stay wrong.
                    speciesLength = CreatureMeasure.BodyLength(transform, Buffer) / (GrowthScale * PassingScale);
                    retryAt = Time.unscaledTime + RetrySeconds;
                }
                return speciesLength;
            }
        }

        /// <summary>The body length on screen now, growth included, in metres; 0 while it cannot be measured.</summary>
        public float Length => SpeciesLength * GrowthScale;

        /// <summary>How much to scale a camera tuned on the species model: 1 before any growth.</summary>
        public float FramingScale => CreatureFraming.Scale(Length, SpeciesLength);

        private float GrowthScale
        {
            get
            {
                // A bug may have no growth, or get it later: a miss is remembered for a moment, since this is read every frame.
                if (growth == null)
                {
                    if (Time.unscaledTime < growthRetryAt) return 1f;
                    if (!TryGetComponent(out growth))
                    {
                        growthRetryAt = Time.unscaledTime + RetrySeconds;
                        return 1f;
                    }
                }
                return growth.VisualScale;
            }
        }

        public static CreatureSize Ensure(GameObject bug)
        {
            if (bug == null) return null;
            return bug.TryGetComponent(out CreatureSize size) ? size : bug.AddComponent<CreatureSize>();
        }

        /// <summary>The body changed: measure again on next use. Safe on a bug without one.</summary>
        public static void Invalidate(GameObject bug)
        {
            if (bug == null || !bug.TryGetComponent(out CreatureSize size)) return;
            size.speciesLength = 0f;
            size.retryAt = 0f;
            size.growthRetryAt = 0f;
        }
    }
}
