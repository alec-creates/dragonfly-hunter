using UnityEngine;

namespace DragonflyHunter.Nymph
{
    /// <summary>
    /// Tilted top-down follow camera for the nymph stage.
    /// Kept dependency-free on purpose; can be swapped for a Cinemachine camera later.
    /// </summary>
    public class TopDownCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [SerializeField] private float height = 14f;
        [SerializeField] private float distanceBehind = 8f;
        [SerializeField] private float smoothTime = 0.15f;

        private Vector3 velocity;

        public void SetTarget(Transform newTarget) => target = newTarget;

        private void LateUpdate()
        {
            if (target == null) return;

            Vector3 desired = target.position + new Vector3(0f, height, -distanceBehind);
            transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity, smoothTime);
            transform.LookAt(target.position);
        }
    }
}
