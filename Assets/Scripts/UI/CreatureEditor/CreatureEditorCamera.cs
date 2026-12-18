using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// The creature editor's studio camera: orbits a target point (right-drag), zooms (scroll) and pans (middle-drag),
    /// all smoothed. <see cref="CreatureEditorScreen"/> feeds it the input so the camera never moves while the mouse is
    /// over a panel. <see cref="Frame"/> fits a creature of any size; <see cref="ResetView"/> goes back to that framing.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CreatureEditorCamera : MonoBehaviour
    {
        [SerializeField] private float defaultYaw = -120f;
        [SerializeField] private float defaultPitch = 20f;
        [Tooltip("Degrees per pixel of right-drag.")]
        [SerializeField] private float orbitSpeed = 0.28f;
        [Tooltip("Fraction of the distance one scroll notch zooms.")]
        [SerializeField] private float zoomStep = 0.12f;
        [Tooltip("Higher follows the input faster.")]
        [SerializeField] private float sharpness = 14f;
        [SerializeField] private float minPitch = -80f;
        [SerializeField] private float maxPitch = 85f;

        private Camera cam;
        private Vector3 target, goalTarget, homeTarget;
        private float yaw, goalYaw, pitch, goalPitch, distance, goalDistance;
        private float homeDistance = 3f;
        private float minDistance = 0.3f;
        private float maxDistance = 12f;

        public Camera Camera => cam != null ? cam : cam = GetComponent<Camera>();

        private void Awake()
        {
            cam = GetComponent<Camera>();
            yaw = goalYaw = defaultYaw;
            pitch = goalPitch = defaultPitch;
            distance = goalDistance = homeDistance;
            Apply();
        }

        /// <summary>Fits <paramref name="bounds"/> (world space) in view and makes that the reset framing.</summary>
        public void Frame(Bounds bounds, bool snap)
        {
            homeTarget = bounds.center;
            float radius = Mathf.Max(bounds.extents.magnitude, 0.05f);
            float halfFov = Camera.fieldOfView * 0.5f * Mathf.Deg2Rad;
            // A little breathing room: the side panels cover part of the screen.
            homeDistance = radius / Mathf.Sin(halfFov) * 1.3f;
            minDistance = radius * 0.6f;
            maxDistance = homeDistance * 4f;
            ResetView();
            if (snap)
            {
                target = goalTarget;
                yaw = goalYaw;
                pitch = goalPitch;
                distance = goalDistance;
                Apply();
            }
        }

        public void ResetView()
        {
            goalTarget = homeTarget;
            goalYaw = defaultYaw;
            goalPitch = defaultPitch;
            goalDistance = homeDistance;
        }

        public void Orbit(Vector2 mouseDelta)
        {
            goalYaw += mouseDelta.x * orbitSpeed;
            goalPitch = Mathf.Clamp(goalPitch - mouseDelta.y * orbitSpeed, minPitch, maxPitch);
        }

        /// <summary>Positive <paramref name="notches"/> zoom in.</summary>
        public void Zoom(float notches)
        {
            goalDistance = Mathf.Clamp(goalDistance * Mathf.Pow(1f - zoomStep, notches), minDistance, maxDistance);
        }

        public void Pan(Vector2 mouseDelta)
        {
            float worldPerPixel = 2f * goalDistance * Mathf.Tan(Camera.fieldOfView * 0.5f * Mathf.Deg2Rad) / Mathf.Max(1, Screen.height);
            Quaternion rotation = Quaternion.Euler(goalPitch, goalYaw, 0f);
            goalTarget -= (rotation * Vector3.right * mouseDelta.x + rotation * Vector3.up * mouseDelta.y) * worldPerPixel;
        }

        private void LateUpdate()
        {
            float k = 1f - Mathf.Exp(-sharpness * Time.unscaledDeltaTime);
            target = Vector3.Lerp(target, goalTarget, k);
            yaw = Mathf.Lerp(yaw, goalYaw, k);
            pitch = Mathf.Lerp(pitch, goalPitch, k);
            distance = Mathf.Lerp(distance, goalDistance, k);
            Apply();
        }

        private void Apply()
        {
            Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
            transform.SetPositionAndRotation(target + rotation * new Vector3(0f, 0f, -distance), rotation);
            Camera.nearClipPlane = Mathf.Max(0.01f, distance * 0.02f);
        }
    }
}
