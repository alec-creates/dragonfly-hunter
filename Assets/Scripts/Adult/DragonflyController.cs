using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Arcade flight for the adult dragonfly. The player aims with the mouse or right stick and
    /// moves relative to where they look: forward, back, strafe, climb and drop. With no input the
    /// dragonfly brakes to a hover, like the real thing. Dart gives a short burst of speed.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class DragonflyController : MonoBehaviour, IChaseTarget
    {
        [Header("Speed")]
        [SerializeField] private float cruiseSpeed = 9f;
        [SerializeField] private float strafeSpeed = 7f;
        [SerializeField] private float verticalSpeed = 6f;
        [SerializeField] private float acceleration = 30f;
        [Tooltip("How fast the dragonfly brakes to a hover when there is no input.")]
        [SerializeField] private float hoverBrake = 18f;

        [Header("Dart")]
        [SerializeField] private float dartSpeed = 24f;
        [SerializeField] private float dartDuration = 0.25f;
        [SerializeField] private float dartCooldown = 0.8f;

        [Header("Thermal glide")]
        [Tooltip("At or below this speed, Thermal Glide treats the dragonfly as hovering or gliding.")]
        [SerializeField] private float glideSpeed = 3.5f;
        [Tooltip("How much faster the dart cooldown falls while Thermal Glide is gliding.")]
        [SerializeField] private float glideDartRechargeScale = 2.2f;

        [Header("Molt husk")]
        [Tooltip("Speed of the burst away from a bird when Molt Husk spends a shield.")]
        [SerializeField] private float huskBurstSpeed = 22f;

        [Header("Look")]
        [SerializeField] private float mouseSensitivity = 0.12f;
        [SerializeField] private float stickDegreesPerSecond = 200f;
        [SerializeField] private bool invertY;
        [SerializeField] private float minPitch = -70f;
        [SerializeField] private float maxPitch = 70f;

        [Header("Play area")]
        [Tooltip("Half the size of the flyable area on X (x) and Z (y), centred on the world origin.")]
        [SerializeField] private Vector2 arenaHalfSize = new Vector2(45f, 45f);
        [SerializeField] private float minHeight = 0.6f;
        [SerializeField] private float maxHeight = 25f;

        [Header("Visuals")]
        [Tooltip("Child that holds the body mesh. It banks into turns; the root does not.")]
        [SerializeField] private Transform model;
        [SerializeField] private float maxBankDegrees = 55f;
        [Tooltip("How much of the bank comes from A/D strafing (the rest comes from turning with the mouse).")]
        [SerializeField] private float strafeBankWeight = 1f;
        [SerializeField] private float bankResponsiveness = 8f;

        private Rigidbody body;
        private float yaw;
        private float pitch;
        private float yawRate;
        private float dartTimeLeft;
        private float dartCooldownLeft;
        private float bank;

        /// <summary>Where the player is aiming. The camera and aim assist use this.</summary>
        public Quaternion LookRotation => Quaternion.Euler(pitch, yaw, 0f);
        public Vector3 Velocity => body.linearVelocity;
        public bool IsDarting => dartTimeLeft > 0f;
        public float DartReadiness => 1f - Mathf.Clamp01(dartCooldownLeft / DartCooldown);
        /// <summary>Hovering or moving slowly enough for Thermal Glide. Not true during a dart.</summary>
        public bool IsGliding => !IsDarting && body != null && body.linearVelocity.sqrMagnitude <= glideSpeed * glideSpeed;
        /// <summary>The speed used to work out intercept points for the lead indicator.</summary>
        public float InterceptSpeed => cruiseSpeed * SpeedScale;
        /// <summary>Current visual bank in degrees (negative = rolling right). The camera leans with it.</summary>
        public float Bank => bank;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            yaw = transform.eulerAngles.y;
            WingBuzz.Ensure(gameObject);
        }

        private static float SpeedScale => Traits.Get(Stat.FlySpeed);
        private float DartCooldown => dartCooldown * Traits.Get(Stat.DartCooldown);

        /// <summary>No flying while dead, between generations, during a fade, or while a mid-run perk card is open.</summary>
        private static bool InputBlocked => GameSession.GameplayPaused || FlightInput.Suppressed;

        private void OnEnable() => LockCursor(true);
        private void OnDisable() => LockCursor(false);

        private void Update()
        {
            if (InputBlocked)
            {
                // Free the mouse for the evolution and end screens.
                if (Cursor.lockState == CursorLockMode.Locked) LockCursor(false);
                dartTimeLeft = 0f;
                UpdateBank();
                return;
            }

            if (FlightInput.ReleaseCursorPressed) LockCursor(false);
            else if (FlightInput.ClickPressed && Cursor.lockState != CursorLockMode.Locked) LockCursor(true);

            // Look: mouse is already a per-frame delta; the stick is a rate.
            Vector2 mouse = FlightInput.MouseLookDelta * mouseSensitivity;
            Vector2 stick = FlightInput.StickLook * stickDegreesPerSecond * Time.deltaTime;
            Vector2 look = mouse + stick;

            float previousYaw = yaw;
            yaw += look.x;
            pitch += (invertY ? 1f : -1f) * look.y;
            pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            yawRate = Time.deltaTime > 0f ? Mathf.DeltaAngle(previousYaw, yaw) / Time.deltaTime : 0f;

            dartTimeLeft = Mathf.Max(0f, dartTimeLeft - Time.deltaTime);
            float cooldownStep = Time.deltaTime;
            if (IsGliding && Traits.HasHook(MutationHook.ThermalGlide)) cooldownStep *= glideDartRechargeScale;
            dartCooldownLeft = Mathf.Max(0f, dartCooldownLeft - cooldownStep);
            if (dartCooldownLeft <= 0f && FlightInput.DartPressed)
            {
                dartTimeLeft = dartDuration;
                dartCooldownLeft = DartCooldown;
            }

            UpdateBank();
        }

        private void FixedUpdate()
        {
            if (InputBlocked)
            {
                body.linearVelocity = Vector3.zero;
                return;
            }

            Quaternion look = LookRotation;
            body.MoveRotation(Quaternion.Euler(0f, yaw, 0f));

            if (ApplyHuskBurst()) return;

            Vector3 target;
            if (IsDarting)
            {
                // Dart straight along the aim line: this is the "strike" that closes the gap on prey.
                target = look * Vector3.forward * dartSpeed * SpeedScale;
                body.linearVelocity = Vector3.MoveTowards(body.linearVelocity, target, acceleration * 4f * Time.fixedDeltaTime);
            }
            else
            {
                Vector2 move = InputBlocked ? Vector2.zero : FlightInput.Move;
                float vertical = InputBlocked ? 0f : FlightInput.Vertical;
                target = (look * new Vector3(move.x * strafeSpeed, 0f, move.y * cruiseSpeed)
                          + Vector3.up * vertical * verticalSpeed) * SpeedScale;

                bool hasInput = move.sqrMagnitude > 0.01f || Mathf.Abs(vertical) > 0.01f;
                // TurnSpeed (parts) is how quickly the velocity swings to a new heading: wide turns with Speedy Wings.
                float rate = hasInput ? acceleration * Traits.Get(Stat.TurnSpeed) : hoverBrake;
                body.linearVelocity = Vector3.MoveTowards(body.linearVelocity, target, rate * Time.fixedDeltaTime);
            }

            KeepInsideArena();
        }

        private bool ApplyHuskBurst()
        {
            RunState run = RunState.Instance;
            if (run == null || !run.HuskBurstActive) return false;
            Vector3 dir = run.HuskBurstDirection;
            if (dir.sqrMagnitude < 0.01f) dir = LookRotation * Vector3.forward;
            body.linearVelocity = dir * huskBurstSpeed;
            KeepInsideArena();
            return true;
        }

        /// <summary>A respawn in the shared marsh: stop dead at the new pose, facing its direction, with the dart ready.</summary>
        public void ResetForNewLife(Vector3 position, Quaternion rotation)
        {
            body.position = position;
            body.rotation = Quaternion.Euler(0f, rotation.eulerAngles.y, 0f);
            body.linearVelocity = Vector3.zero;
            yaw = rotation.eulerAngles.y;
            pitch = 0f;
            yawRate = 0f;
            bank = 0f;
            dartTimeLeft = 0f;
            dartCooldownLeft = 0f;
        }

        /// <summary>Small steering nudge, in degrees, used by aim assist.</summary>
        public void NudgeLook(float yawDegrees, float pitchDegrees)
        {
            yaw += yawDegrees;
            pitch = Mathf.Clamp(pitch + pitchDegrees, minPitch, maxPitch);
        }

        private void KeepInsideArena()
        {
            Vector3 p = body.position;
            Vector3 v = body.linearVelocity;

            if (p.y < minHeight && v.y < 0f) v.y = 0f;
            if (p.y > maxHeight && v.y > 0f) v.y = 0f;
            if (Mathf.Abs(p.x) > arenaHalfSize.x && Mathf.Sign(v.x) == Mathf.Sign(p.x)) v.x = 0f;
            if (Mathf.Abs(p.z) > arenaHalfSize.y && Mathf.Sign(v.z) == Mathf.Sign(p.z)) v.z = 0f;

            body.linearVelocity = v;
        }

        private void UpdateBank()
        {
            if (model == null) return;

            // Bank into strafes and turns, and pitch the body to follow the aim.
            float strafe = InputBlocked ? 0f : FlightInput.Move.x;
            float targetBank = -Mathf.Clamp(strafe * strafeBankWeight + yawRate / 300f, -1f, 1f) * maxBankDegrees;
            bank = Mathf.Lerp(bank, targetBank, 1f - Mathf.Exp(-bankResponsiveness * Time.deltaTime));
            model.localRotation = Quaternion.Euler(pitch, 0f, bank);
        }

        private static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
