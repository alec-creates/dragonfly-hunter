using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Nymph
{
    /// <summary>
    /// Moves the dragonfly nymph on a flat underwater plane (X/Z), seen from a top-down camera.
    /// Swims with smooth acceleration, turns to face its movement, and can do a short dash
    /// (real nymphs jet water out of their abdomen to escape).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class NymphController : MonoBehaviour
    {
        [Header("Swimming")]
        [SerializeField] private float swimSpeed = 4f;
        [SerializeField] private float acceleration = 14f;
        [SerializeField] private float turnSpeedDegrees = 540f;

        [Header("Jet dash")]
        [SerializeField] private float dashSpeed = 11f;
        [SerializeField] private float dashDuration = 0.18f;
        [SerializeField] private float dashCooldown = 0.9f;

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
            bool dead = RunState.Instance != null && RunState.Instance.IsDead;
            moveInput = dead ? Vector2.zero : NymphInput.Move;

            dashCooldownLeft = Mathf.Max(0f, dashCooldownLeft - Time.deltaTime);
            dashTimeLeft = Mathf.Max(0f, dashTimeLeft - Time.deltaTime);

            if (!dead && dashCooldownLeft <= 0f && NymphInput.DashPressed)
            {
                // Dash toward the stick direction, or straight ahead if no input.
                Vector3 input = new Vector3(moveInput.x, 0f, moveInput.y);
                dashDirection = input.sqrMagnitude > 0.01f ? input.normalized : transform.forward;
                dashTimeLeft = dashDuration;
                dashCooldownLeft = dashCooldown;
            }
        }

        private void FixedUpdate()
        {
            if (dashTimeLeft > 0f)
            {
                body.linearVelocity = dashDirection * dashSpeed;
            }
            else
            {
                Vector3 target = new Vector3(moveInput.x, 0f, moveInput.y) * swimSpeed;
                body.linearVelocity = Vector3.MoveTowards(body.linearVelocity, target, acceleration * Time.fixedDeltaTime);
            }

            // Face the direction of travel.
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
