using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Nymph
{
    /// <summary>
    /// Moves the dragonfly nymph on a flat underwater plane (X/Z), seen from a top-down camera.
    /// Swims with smooth acceleration, turns to face its movement, and can do a short dash
    /// (real nymphs jet water out of their abdomen to escape).
    ///
    /// Two control schemes:
    /// - Tank (default): W/S swim forward and back along the way the nymph faces, A/D turn it.
    /// - CameraRelative: the stick or WASD points the direction to swim on screen.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class NymphController : MonoBehaviour
    {
        public enum ControlScheme { Tank, CameraRelative }

        [Header("Controls")]
        [SerializeField] private ControlScheme controlScheme = ControlScheme.Tank;
        [Tooltip("Tank controls: how fast A/D turn the nymph.")]
        [SerializeField] private float tankTurnDegreesPerSecond = 220f;
        [Tooltip("Tank controls: swimming backward is slower than forward.")]
        [SerializeField] private float backwardSpeedMultiplier = 0.5f;

        [Header("Swimming")]
        [SerializeField] private float swimSpeed = 4f;
        [SerializeField] private float acceleration = 14f;
        [SerializeField] private float turnSpeedDegrees = 540f;

        [Header("Jet dash")]
        [SerializeField] private float dashSpeed = 11f;
        [SerializeField] private float dashDuration = 0.18f;
        [SerializeField] private float dashCooldown = 0.9f;

        private float SwimSpeed => swimSpeed * Traits.Get(Stat.NymphSwimSpeed);

        private Rigidbody body;
        private Vector2 moveInput;
        private Vector3 dashDirection;
        private float dashTimeLeft;
        private float dashCooldownLeft;
        private int coverCount;

        /// <summary>True while the nymph is inside at least one cover zone (reeds, weeds).</summary>
        public bool IsHidden => coverCount > 0;

        /// <summary>0 to 1: how ready the dash is. Used by the HUD.</summary>
        public float DashReadiness => 1f - Mathf.Clamp01(dashCooldownLeft / dashCooldown);

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotation;
        }

        private void Update()
        {
            bool dead = (RunState.Instance != null && RunState.Instance.IsDead) ||
                        (GameSession.Exists && (GameSession.Instance.GenerationComplete || GameSession.Instance.IsTransitioning));
            moveInput = dead ? Vector2.zero : NymphInput.Move;

            dashCooldownLeft = Mathf.Max(0f, dashCooldownLeft - Time.deltaTime);
            dashTimeLeft = Mathf.Max(0f, dashTimeLeft - Time.deltaTime);

            if (!dead && dashCooldownLeft <= 0f && NymphInput.DashPressed)
            {
                // Tank: dash where the nymph faces. Camera-relative: toward the input, or ahead if none.
                Vector3 input = new Vector3(moveInput.x, 0f, moveInput.y);
                dashDirection = controlScheme == ControlScheme.CameraRelative && input.sqrMagnitude > 0.01f
                    ? input.normalized
                    : transform.forward;
                dashTimeLeft = dashDuration;
                dashCooldownLeft = dashCooldown;
            }
        }

        private void FixedUpdate()
        {
            if (controlScheme == ControlScheme.Tank) TankMove();
            else CameraRelativeMove();
        }

        /// <summary>A/D turn the nymph; W/S swim along the way it faces.</summary>
        private void TankMove()
        {
            float turn = moveInput.x * tankTurnDegreesPerSecond * Time.fixedDeltaTime;
            Quaternion rotation = body.rotation * Quaternion.Euler(0f, turn, 0f);
            body.MoveRotation(rotation);

            Vector3 forward = rotation * Vector3.forward;
            if (dashTimeLeft > 0f)
            {
                body.linearVelocity = dashDirection * dashSpeed;
                return;
            }

            float throttle = moveInput.y >= 0f ? moveInput.y : moveInput.y * backwardSpeedMultiplier;
            Vector3 target = forward * throttle * SwimSpeed;
            body.linearVelocity = Vector3.MoveTowards(body.linearVelocity, target, acceleration * Time.fixedDeltaTime);
        }

        /// <summary>Input points the swim direction on screen; the nymph turns to face where it goes.</summary>
        private void CameraRelativeMove()
        {
            if (dashTimeLeft > 0f)
            {
                body.linearVelocity = dashDirection * dashSpeed;
            }
            else
            {
                Vector3 target = new Vector3(moveInput.x, 0f, moveInput.y) * SwimSpeed;
                body.linearVelocity = Vector3.MoveTowards(body.linearVelocity, target, acceleration * Time.fixedDeltaTime);
            }

            Vector3 flat = body.linearVelocity;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.05f)
            {
                Quaternion facing = Quaternion.LookRotation(flat.normalized, Vector3.up);
                body.MoveRotation(Quaternion.RotateTowards(body.rotation, facing, turnSpeedDegrees * Time.fixedDeltaTime));
            }
        }

        public void EnterCover() => coverCount++;
        public void ExitCover() => coverCount = Mathf.Max(0, coverCount - 1);
    }
}
