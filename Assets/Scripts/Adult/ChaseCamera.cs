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

        [Header("Feel")]
        [Tooltip("How fast punches, fov kicks, and pitch kicks return. Higher is snappier.")]
        [SerializeField] private float feelSharpness = 8f;
        [SerializeField] private float maxPunch = 0.28f;

        private Camera cam;
        private Vector3 velocity;
        private Vector3 appliedOffset;
        private Vector3 impulse;
        private float appliedFovKick;
        private float fovKick;
        private float pitchKick;
        private float rumbleAmplitude;
        private float rumbleFrequency = 1.5f;
        private float rumblePhase;
        private float holdUntil = -1f;

        public void SetTarget(DragonflyController newTarget)
        {
            target = newTarget;
            follow = newTarget;
        }

        /// <summary>Follows any flyer, such as the moth.</summary>
        public void SetTarget(IChaseTarget newTarget)
        {
            follow = newTarget;
            target = newTarget as DragonflyController;
        }

        private IChaseTarget follow;
        private IChaseTarget Followed => follow != null && (follow as Object) != null ? follow : target;

        /// <summary>The flyer this camera follows (the local player's adult), or null when it has none.</summary>
        public IChaseTarget Following
        {
            get
            {
                IChaseTarget followed = Followed;
                return followed != null && (followed as Object) != null ? followed : null;
            }
        }

        /// <summary>The resting field of view (the player's setting). Darting keeps its kick above it.</summary>
        public float BaseFieldOfView => baseFov;

        public void SetBaseFieldOfView(float degrees)
        {
            if (Mathf.Approximately(degrees, baseFov)) return;
            float dartKick = dartFov - baseFov;
            baseFov = degrees;
            dartFov = degrees + dartKick;
        }

        /// <summary>World-unit rumble added after the chase follow. Call every frame; amplitude 0 clears it.</summary>
        public void SetRumble(float amplitude, float frequency)
        {
            rumbleAmplitude = amplitude > 0f ? amplitude : 0f;
            if (frequency > 0f) rumbleFrequency = frequency;
        }

        /// <summary>A short kick in the view plane.</summary>
        public void Punch(float amplitude)
        {
            if (amplitude <= 0f) return;
            Vector2 disk = UnityEngine.Random.insideUnitCircle;
            impulse += transform.right * (disk.x * amplitude) + transform.up * (disk.y * amplitude);
            if (maxPunch > 0f && impulse.sqrMagnitude > maxPunch * maxPunch)
                impulse *= maxPunch / impulse.magnitude;
        }

        /// <summary>Freezes the view where it is for a moment (a hit-stop that leaves the world running).</summary>
        public void Hold(float seconds)
        {
            if (seconds > 0f) holdUntil = Mathf.Max(holdUntil, Time.unscaledTime + seconds);
        }

        /// <summary>Widens fov and pitches the camera. The larger request wins until it decays.</summary>
        public void KickFov(float degrees, float pitchDegrees)
        {
            if (degrees > fovKick) fovKick = degrees;
            if (Mathf.Abs(pitchDegrees) >= Mathf.Abs(pitchKick)) pitchKick = pitchDegrees;
        }

        private void Awake()
        {
            cam = GetComponent<Camera>();
            cam.fieldOfView = baseFov;
        }

        private void OnDisable() => ClearFeel();

        private void LateUpdate()
        {
            if (Time.unscaledTime < holdUntil) return;
            IChaseTarget followed = Followed;
            if (followed == null || (followed as Object) == null)
            {
                ClearFeel();
                return;
            }

            // Pull last frame's shake off before the follow, or SmoothDamp treats it as real movement.
            transform.position -= appliedOffset;
            float unshakenFov = cam.fieldOfView - appliedFovKick;

            Quaternion look = followed.LookRotation;
            Vector3 pivot = followed.transform.position;
            Vector3 desired = pivot - look * Vector3.forward * distance + Vector3.up * height;

            transform.position = Vector3.SmoothDamp(transform.position, desired, ref velocity, positionSmoothTime);
            Vector3 aimPoint = pivot + look * Vector3.forward * lookAhead;
            Quaternion follow = Quaternion.LookRotation(aimPoint - transform.position, Vector3.up)
                                 * Quaternion.Euler(0f, 0f, followed.Bank * bankFollow);

            appliedOffset = FeelOffset();
            transform.position += appliedOffset;
            transform.rotation = follow * Quaternion.Euler(pitchKick, 0f, 0f);
            pitchKick = Decay(pitchKick);

            float targetFov = followed.IsDarting ? dartFov : baseFov;
            unshakenFov = Mathf.Lerp(unshakenFov, targetFov, fovLerpSpeed * Time.deltaTime);
            appliedFovKick = fovKick;
            cam.fieldOfView = unshakenFov + appliedFovKick;
            fovKick = Decay(fovKick);
        }

        private void ClearFeel()
        {
            transform.position -= appliedOffset;
            appliedOffset = Vector3.zero;
            impulse = Vector3.zero;
            rumbleAmplitude = 0f;
            if (cam != null) cam.fieldOfView -= appliedFovKick;
            appliedFovKick = 0f;
            fovKick = 0f;
            pitchKick = 0f;
        }

        private Vector3 FeelOffset()
        {
            impulse = Decay(impulse);
            if (rumbleAmplitude <= 0.0001f) return impulse;

            rumblePhase += Time.unscaledDeltaTime * rumbleFrequency;
            float along = Mathf.Sin(rumblePhase * 6.2831853f);
            float up = Mathf.Sin(rumblePhase * 4.586f + 1.3f);
            return impulse + transform.right * (along * rumbleAmplitude) + transform.up * (up * rumbleAmplitude * 0.65f);
        }

        private float Decay(float value)
        {
            if (feelSharpness <= 0f) return 0f;
            return value * Mathf.Exp(-feelSharpness * Time.unscaledDeltaTime);
        }

        private Vector3 Decay(Vector3 value)
        {
            if (feelSharpness <= 0f) return Vector3.zero;
            return value * Mathf.Exp(-feelSharpness * Time.unscaledDeltaTime);
        }
    }
}
