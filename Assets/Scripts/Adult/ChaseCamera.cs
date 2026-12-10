using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Third-person chase camera that sits behind and slightly above where the dragonfly is aiming.
    /// Widens the field of view while darting so speed reads on screen.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public class ChaseCamera : MonoBehaviour
    {
        [SerializeField] private DragonflyController target;
        [SerializeField] private float distance = 4.5f;
        [SerializeField] private float height = 1.2f;
        [SerializeField] private float lookAhead = 6f;
        [SerializeField] private float positionSmoothTime = 0.06f;
        [Tooltip("Fraction of the dragonfly's bank the camera rolls with. 0 = level horizon.")]
        [SerializeField] private float bankFollow = 0.25f;

        [Header("Field of view")]
        [SerializeField] private float baseFov = 70f;
        [SerializeField] private float dartFov = 88f;
        [SerializeField] private float fovLerpSpeed = 8f;

        private Camera cam;
        private Vector3 velocity;

        public void SetTarget(DragonflyController newTarget) => target = newTarget;

        private void Awake()
        {
            cam = GetComponent<Camera>();
            cam.fieldOfView = baseFov;
        }

        private void LateUpdate()
        {
            if (target == null) return;

            Quaternion look = target.LookRotation;
            Vector3 pivot = target.transform.position;
            Vector3 desired = pivot - look * Vector3.forward * distance + Vector3.up * height;

            transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity, positionSmoothTime);
            Vector3 aimPoint = pivot + look * Vector3.forward * lookAhead;
            transform.rotation = Quaternion.LookRotation(aimPoint - transform.position, Vector3.up)
                                 * Quaternion.Euler(0f, 0f, target.Bank * bankFollow);

            float fov = target.IsDarting ? dartFov : baseFov;
            cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, fov, fovLerpSpeed * Time.deltaTime);
        }
    }
}
