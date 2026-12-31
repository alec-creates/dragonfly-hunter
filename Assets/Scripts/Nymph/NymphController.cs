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
    /// - CameraRelative (default): W swims where the orbiting <see cref="TopDownCamera"/> looks, A/D strafe across it,
    ///   and the nymph turns to face where it swims.
    /// - Tank: W/S swim forward and back along the way the nymph faces, A/D turn it.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class NymphController : MonoBehaviour, ILifeBody
    {
        public enum ControlScheme { Tank, CameraRelative }

        [Header("Controls")]
        [SerializeField] private ControlScheme controlScheme = ControlScheme.CameraRelative;
        [Tooltip("Safe spawn patches on the pond floor. A new life starts in the one furthest from every fish.")]
        [SerializeField] private NymphNursery[] nurseries;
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
        [Tooltip("After leaving reeds, this long still counts as cover for the Reed Ambush mutation.")]
        [SerializeField] private float ambushGraceSeconds = 0.45f;

        [Header("Molt husk")]
        [Tooltip("Speed of the burst away from a predator when Molt Husk spends a shield.")]
        [SerializeField] private float huskBurstSpeed = 14f;

        private float SwimSpeed => swimSpeed * Traits.Get(Stat.NymphSwimSpeed);
        // Jet Fin scales the jet. The serialized fields stay the baseline.
        private float DashSpeed => dashSpeed * Traits.Get(Stat.NymphDashSpeed);
        private float DashDuration => dashDuration * Traits.Get(Stat.NymphDashDuration);

        private Rigidbody body;
        private Vector2 moveInput;
        private Vector3 dashDirection;
        private float dashTimeLeft;
        private float dashCooldownLeft;
        private float coverGraceLeft;
        private int coverCount;
        private TopDownCamera follow;
        private bool followSearched;

        /// <summary>True while the nymph is inside at least one cover zone (reeds, weeds).</summary>
        public bool IsHidden => coverCount > 0;
        /// <summary>Hidden, or just left the reeds. Reed Ambush pays off in this window.</summary>
        public bool InAmbushWindow => IsHidden || coverGraceLeft > 0f;

        /// <summary>0 to 1: how ready the dash is. Used by the HUD.</summary>
        public float DashReadiness => 1f - Mathf.Clamp01(dashCooldownLeft / dashCooldown);

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotation;
            RigAnimator.Ensure<SwimWag>(gameObject, transform);
        }

        private void Update()
        {
            if (GameSession.GameplayPaused)
            {
                moveInput = Vector2.zero;
                dashTimeLeft = 0f;
                return;
            }

            moveInput = NymphInput.Move;
            coverGraceLeft = Mathf.Max(0f, coverGraceLeft - Time.deltaTime);

            dashCooldownLeft = Mathf.Max(0f, dashCooldownLeft - Time.deltaTime);
            dashTimeLeft = Mathf.Max(0f, dashTimeLeft - Time.deltaTime);

            if (dashCooldownLeft <= 0f && NymphInput.DashPressed)
            {
                // Tank: dash where the nymph faces. Camera-relative: toward the input, or ahead if none.
                Vector3 input = CameraRelativeInput();
                dashDirection = controlScheme == ControlScheme.CameraRelative && input.sqrMagnitude > 0.01f
                    ? input.normalized
                    : transform.forward;
                dashTimeLeft = DashDuration;
                dashCooldownLeft = dashCooldown;
            }
        }

        private void FixedUpdate()
        {
            if (GameSession.GameplayPaused)
            {
                body.linearVelocity = Vector3.zero;
                return;
            }
            if (ApplyHuskBurst()) return;
            if (controlScheme == ControlScheme.Tank) TankMove();
            else CameraRelativeMove();
        }

        private bool ApplyHuskBurst()
        {
            RunState run = RunState.Instance;
            if (run == null || !run.HuskBurstActive) return false;
            Vector3 dir = run.HuskBurstDirection;
            if (dir.sqrMagnitude < 0.01f) dir = transform.forward;
            body.linearVelocity = dir * huskBurstSpeed;
            return true;
        }

        public void ResetDashCooldown() => dashCooldownLeft = 0f;

        /// <summary>A/D turn the nymph; W/S swim along the way it faces.</summary>
        private void TankMove()
        {
            float turn = moveInput.x * tankTurnDegreesPerSecond * Time.fixedDeltaTime;
            Quaternion rotation = body.rotation * Quaternion.Euler(0f, turn, 0f);
            body.MoveRotation(rotation);

            Vector3 forward = rotation * Vector3.forward;
            if (dashTimeLeft > 0f)
            {
                body.linearVelocity = dashDirection * DashSpeed;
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
                body.linearVelocity = dashDirection * DashSpeed;
            }
            else
            {
                Vector3 target = CameraRelativeInput() * SwimSpeed;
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

        // The stick turned to the camera's facing: W swims the way the camera looks.
        private Vector3 CameraRelativeInput()
        {
            if (follow == null && !followSearched)
            {
                // A sandbox nymph placed in the scene never had BeginLife hand it the camera: look once.
                follow = FindAnyObjectByType<TopDownCamera>(FindObjectsInactive.Include);
                followSearched = true;
            }
            return JuvenileOrbit.MoveDirection(moveInput, TopDownCamera.MoveYaw(follow));
        }

        /// <summary>
        /// The scene's nymph, found even while it is switched off (the adult stage of the live marsh). Pond creatures
        /// keep this and treat an inactive nymph as absent, see <see cref="IsInPlay"/>.
        /// </summary>
        public static NymphController FindInScene() => FindAnyObjectByType<NymphController>(FindObjectsInactive.Include);

        /// <summary>True for a nymph that is in the pond right now; false while the player is an adult.</summary>
        public static bool IsInPlay(NymphController nymph) => nymph != null && nymph.isActiveAndEnabled;

        /// <summary>
        /// A new life starts here: still, dash ready, out of every reed bed. With nurseries on the pond floor it
        /// starts in the one furthest from every fish instead, so a fish cannot be waiting at the spawn.
        /// </summary>
        public void BeginLife(Vector3 position, Quaternion rotation)
        {
            position = SafestNursery(position);
            transform.SetPositionAndRotation(position, rotation);
            if (body != null)
            {
                body.position = position;
                body.rotation = rotation;
                body.linearVelocity = Vector3.zero;
            }
            moveInput = Vector2.zero;
            dashTimeLeft = 0f;
            dashCooldownLeft = 0f;
            coverGraceLeft = 0f;
            coverCount = 0;
            // The top-down camera may have followed a moth larva in an earlier lineage.
            follow = FindAnyObjectByType<TopDownCamera>(FindObjectsInactive.Include);
            if (follow != null) follow.SetTarget(transform);
        }

        private Vector3 SafestNursery(Vector3 fallback)
        {
            if (nurseries == null || nurseries.Length == 0) return fallback;
            FishPredator[] fish = FindObjectsByType<FishPredator>();
            NymphNursery best = null;
            float bestDistance = -1f;
            for (int i = 0; i < nurseries.Length; i++)
            {
                NymphNursery nursery = nurseries[i];
                if (nursery == null) continue;
                float nearestFish = float.MaxValue;
                for (int f = 0; f < fish.Length; f++)
                    nearestFish = Mathf.Min(nearestFish, (fish[f].transform.position - nursery.transform.position).sqrMagnitude);
                if (nearestFish > bestDistance)
                {
                    bestDistance = nearestFish;
                    best = nursery;
                }
            }
            if (best == null) return fallback;
            Vector3 p = best.transform.position;
            return new Vector3(p.x, fallback.y, p.z);
        }

        public void EnterCover() => coverCount++;

        public void ExitCover()
        {
            coverCount = Mathf.Max(0, coverCount - 1);
            if (coverCount == 0) coverGraceLeft = ambushGraceSeconds;
        }
    }
}
