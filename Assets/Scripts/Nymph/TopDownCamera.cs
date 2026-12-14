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
        [Tooltip("Further than this from where it should be (a new life, a new target, the camera handed over from the " +
                 "adult), the camera jumps instead of gliding, so it never sweeps through the marsh floor and water above the pond.")]
        [SerializeField] private float snapDistance = 5f;

        [Header("Feel")]
        [Tooltip("How fast a punch returns to the follow. Higher is snappier.")]
        [SerializeField] private float punchSharpness = 14f;
        [SerializeField] private float maxPunch = 0.85f;

        private Vector3 velocity;
        private Vector3 appliedOffset;
        private Vector3 impulse;
        private float rumbleAmplitude;
        private float rumbleFrequency = 1.5f;
        private float rumblePhase;

        private bool snapNext = true;

        public void SetTarget(Transform newTarget)
        {
            if (newTarget != target) snapNext = true;
            target = newTarget;
        }

        private void OnEnable() => snapNext = true;

        /// <summary>World-unit rumble added after the follow. Call every frame; amplitude 0 clears it.</summary>
        public void SetRumble(float amplitude, float frequency)
        {
            rumbleAmplitude = amplitude > 0f ? amplitude : 0f;
            if (frequency > 0f) rumbleFrequency = frequency;
        }

        /// <summary>A short positional kick in the view plane. Used for strikes, catches, and shield hits.</summary>
        public void Punch(float amplitude)
        {
            if (amplitude <= 0f) return;
            Vector2 disk = UnityEngine.Random.insideUnitCircle;
            impulse += transform.right * (disk.x * amplitude) + transform.up * (disk.y * amplitude);
            float cap = maxPunch;
            if (cap > 0f && impulse.sqrMagnitude > cap * cap)
                impulse *= cap / impulse.magnitude;
        }

        private void OnDisable() => ClearFeel();

        private void LateUpdate()
        {
            if (target == null)
            {
                ClearFeel();
                return;
            }

            // SmoothDamp has to see the unshaken position, or the rumble is absorbed into the follow.
            transform.position -= appliedOffset;

            Vector3 desired = target.position + new Vector3(0f, height, -distanceBehind);
            if (snapNext || (transform.position - desired).sqrMagnitude > snapDistance * snapDistance)
            {
                transform.position = desired;
                velocity = Vector3.zero;
                snapNext = false;
            }
            else
            {
                transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity, smoothTime);
            }
            transform.LookAt(target.position);

            appliedOffset = FeelOffset();
            transform.position += appliedOffset;
        }

        private void ClearFeel()
        {
            transform.position -= appliedOffset;
            appliedOffset = Vector3.zero;
            impulse = Vector3.zero;
            rumbleAmplitude = 0f;
        }

        private Vector3 FeelOffset()
        {
            float dt = Time.unscaledDeltaTime;
            if (punchSharpness <= 0f) impulse = Vector3.zero;
            else impulse *= Mathf.Exp(-punchSharpness * dt);

            if (rumbleAmplitude <= 0.0001f) return impulse;

            rumblePhase += dt * rumbleFrequency;
            float along = Mathf.Sin(rumblePhase * 6.2831853f);
            float up = Mathf.Sin(rumblePhase * 4.586f + 1.3f);
            return impulse + transform.right * (along * rumbleAmplitude) + transform.up * (up * rumbleAmplitude * 0.6f);
        }
    }
}
