using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// A played adult's measured size for its follow camera: the body length on screen now (a worn Creature Editor
    /// blueprint when one is on, see <see cref="CreatureMeasure"/>) against the species model's, and the camera scale
    /// that follows (<see cref="CreatureFraming"/>). Measured lazily and cached; whatever changes the body's looks (a
    /// blueprint swapping on or off, a new parts build) calls <see cref="Invalidate(GameObject)"/>. A body with no meshes
    /// yet (a model built after spawn) is measured again a little later instead of caching zero.
    /// </summary>
    public sealed class CreatureSize : MonoBehaviour
    {
        private const float RetrySeconds = 0.5f;
        private static readonly List<MeshFilter> Buffer = new List<MeshFilter>();

        private float visibleLength = -1f;
        private float defaultLength = -1f;
        private float retryAt;

        /// <summary>The body length on screen, in metres, or 0 while it cannot be measured.</summary>
        public float VisibleLength
        {
            get
            {
                Refresh();
                return visibleLength;
            }
        }

        /// <summary>The species model's body length, in metres, even while a blueprint hides it; 0 while unknown.</summary>
        public float DefaultLength
        {
            get
            {
                Refresh();
                return defaultLength;
            }
        }

        /// <summary>How much to scale a camera tuned on the species model: 1 for the default look.</summary>
        public float FramingScale => CreatureFraming.Scale(VisibleLength, DefaultLength);

        public static CreatureSize Ensure(GameObject bug)
        {
            if (bug == null) return null;
            return bug.TryGetComponent(out CreatureSize size) ? size : bug.AddComponent<CreatureSize>();
        }

        /// <summary>The body's looks changed: measure again on next use. Safe on a bug without one.</summary>
        public static void Invalidate(GameObject bug)
        {
            if (bug != null && bug.TryGetComponent(out CreatureSize size)) size.Invalidate();
        }

        public void Invalidate()
        {
            visibleLength = -1f;
            defaultLength = -1f;
            retryAt = 0f;
        }

        private void Refresh()
        {
            bool known = visibleLength > 0f && defaultLength > 0f;
            if (known || (visibleLength >= 0f && Time.unscaledTime < retryAt)) return;
            visibleLength = CreatureMeasure.BodyLength(transform, CreatureMeasureMode.Visible, Buffer);
            defaultLength = CreatureMeasure.BodyLength(transform, CreatureMeasureMode.Default, Buffer);
            retryAt = Time.unscaledTime + RetrySeconds;
        }
    }
}
