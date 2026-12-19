using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Nymph
{
    /// <summary>
    /// Tilted top-down follow camera for the juvenile stages. On land it frames the juvenile from about 10 m
    /// (<see cref="JuvenileView"/>: 9 m up, 4.5 m back) so food and rival juveniles read clearly; a smaller juvenile (the
    /// mantis nymph) asks for a closer framing when it takes the camera (<see cref="SetTarget(Transform, float, float)"/>). Under water (the dragonfly nymph's pond) it drops low and
    /// close, toward the side-on view of the style B concept (about 16 degrees down from 3.4 m), easing between
    /// the two as the target crosses <see cref="UnderwaterView.Below"/>. The camera never turns, so controls are unchanged.
    /// Kept dependency-free on purpose; can be swapped for a Cinemachine camera later.
    /// </summary>
    public class TopDownCamera : MonoBehaviour
    {
        [SerializeField] private Transform target;
        [Tooltip("Metres above the juvenile on land: close enough to read it, the food around it and rival juveniles.")]
        [SerializeField] private float height = JuvenileView.DefaultHeight;
        [SerializeField] private float distanceBehind = JuvenileView.DefaultDistanceBehind;
        [SerializeField] private float smoothTime = 0.15f;
        [Tooltip("Further than this from where it should be (a new life, a new target, the camera handed over from the " +
                 "adult), the camera jumps instead of gliding, so it never sweeps through the marsh floor and water above the pond.")]
        [SerializeField] private float snapDistance = 5f;

        [Header("Under water")]
        [Tooltip("Tilt the camera toward a side-on view while the target is under water (the nymph pond).")]
        [SerializeField] private bool underwaterTilt = true;
        [Tooltip("Degrees below the horizon the camera looks down at the nymph.")]
        [SerializeField, Range(5f, 80f)] private float underwaterPitch = UnderwaterView.DefaultPitch;
        [Tooltip("Metres from the camera to the nymph under water.")]
        [SerializeField, Min(1f)] private float underwaterDistance = UnderwaterView.DefaultDistance;
        [Tooltip("Looks this far above the nymph, so the water ahead fills more of the screen than the floor behind.")]
        [SerializeField] private float underwaterAimLift = 0.35f;
        [Tooltip("Seconds to ease between the land and water views.")]
        [SerializeField, Min(0.01f)] private float tiltBlendSeconds = 0.6f;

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
        private float tilt = -1f;
        private bool framed;
        private float framedHeight;
        private float framedBehind;

        /// <summary>Whether the under-water tilt is on (a setting; on by default).</summary>
        public bool UnderwaterTilt
        {
            get => underwaterTilt;
            set => underwaterTilt = value;
        }


        /// <summary>Metres above the target on land right now: the target's own framing, or the Inspector height.</summary>
        public float Height => framed ? framedHeight : height;

        /// <summary>Metres behind the target on land right now.</summary>
        public float DistanceBehind => framed ? framedBehind : distanceBehind;

        /// <summary>Follows <paramref name="newTarget"/> at the Inspector framing.</summary>
        public void SetTarget(Transform newTarget)
        {
            if (newTarget != target) snapNext = true;
            target = newTarget;
            framed = false;
        }

        /// <summary>Follows <paramref name="newTarget"/> at its own land framing, until another target takes the camera.</summary>
        public void SetTarget(Transform newTarget, float landHeight, float landDistanceBehind)
        {
            if (newTarget != target || !framed || landHeight != framedHeight || landDistanceBehind != framedBehind) snapNext = true;
            target = newTarget;
            framed = true;
            framedHeight = landHeight;
            framedBehind = landDistanceBehind;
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

            bool wet = underwaterTilt && UnderwaterView.IsUnder(target.position.y);
            float goal = wet ? 1f : 0f;
            tilt = snapNext || tilt < 0f ? goal : Mathf.MoveTowards(tilt, goal, Time.deltaTime / tiltBlendSeconds);
            float t = Mathf.SmoothStep(0f, 1f, tilt);
            Vector3 offset = Vector3.Lerp(JuvenileView.Offset(Height, DistanceBehind), UnderwaterView.Offset(underwaterPitch, underwaterDistance), t);
            Vector3 aim = target.position + Vector3.up * (underwaterAimLift * t);

            Vector3 desired = aim + offset;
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
            transform.LookAt(aim);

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
