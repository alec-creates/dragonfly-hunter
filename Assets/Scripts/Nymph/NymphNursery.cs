using UnityEngine;

namespace DragonflyHunter.Nymph
{
    /// <summary>
    /// A shaded nursery patch on the pond floor where a nymph life starts. Fish will not swim into it, cannot see
    /// or bite a nymph inside it, and drop a chase that leads there, so a fish can never camp a respawn.
    /// A new nymph life starts in the nursery furthest from every fish.
    /// </summary>
    public class NymphNursery : MonoBehaviour
    {
        [Tooltip("Radius of the safe patch, in metres.")]
        [SerializeField] private float radius = 3f;

        public float Radius => radius;

        /// <summary>True if the point is inside the patch, measured flat; <paramref name="margin"/> widens it.</summary>
        public bool Contains(Vector3 point, float margin = 0f)
        {
            Vector3 offset = point - transform.position;
            offset.y = 0f;
            float r = radius + margin;
            return offset.sqrMagnitude <= r * r;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(0.6f, 1f, 0.6f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, radius);
        }
    }
}
