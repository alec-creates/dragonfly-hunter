using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// The adult moth's flight: the dragonfly's controls (mouse to aim, WASD to fly, Space/Ctrl up and down,
    /// Shift to flutter) on a slower, floatier body. It eases into speed, drifts down when you stop climbing, bobs
    /// with each wingbeat, and turns tightly, so it can weave through reeds and grass where a dragonfly would
    /// overshoot. A small body slips between stems. Same arena walls as the dragonfly.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class MothController : MonoBehaviour, IChaseTarget
    {
        [Header("Flight")]
        [SerializeField] private float cruiseSpeed = 5f;
        [SerializeField] private float strafeSpeed = 4.5f;
        [SerializeField] private float verticalSpeed = 3.5f;
        [Tooltip("Low acceleration and brake are the float: the moth drifts into and out of speed.")]
        [SerializeField] private float acceleration = 9f;
        [SerializeField] private float hoverBrake = 4f;
        [Tooltip("Sink speed with no climb input, like a moth settling between beats.")]
        [SerializeField] private float sinkSpeed = 0.6f;
        [SerializeField] private float bobAmplitude = 0.35f;
        [SerializeField] private float bobFrequency = 2.2f;

        [Header("Flutter (Shift)")]
        [SerializeField] private float flutterSpeed = 9f;
        [SerializeField] private float flutterDuration = 0.35f;
        [SerializeField] private float flutterCooldown = 1.2f;

        [Header("Look")]
        [SerializeField] private float mouseSensitivity = 0.14f;
        [SerializeField] private float stickDegreesPerSecond = 240f;
        [SerializeField] private bool invertY;
        [SerializeField] private float minPitch = -60f;
        [SerializeField] private float maxPitch = 60f;

        [Header("Arena")]
        [SerializeField] private Vector2 arenaHalfSize = new Vector2(45f, 45f);
        [SerializeField] private float minHeight = 0.3f;
        [SerializeField] private float maxHeight = 12f;

        [Header("Model")]
        [SerializeField] private Transform model;
        [SerializeField] private float maxBankDegrees = 35f;
        [SerializeField] private float bankResponsiveness = 5f;

        private Rigidbody body;
        private float yaw;
        private float pitch;
        private float yawRate;
        private float bank;
        private float flutterTimeLeft;
        private float flutterCooldownLeft;
        private float bobPhase;

        public Quaternion LookRotation => Quaternion.Euler(pitch, yaw, 0f);
        public Vector3 Velocity => body != null ? body.linearVelocity : Vector3.zero;
        public bool IsDarting => flutterTimeLeft > 0f;
        public float Bank => bank;
        public float FlutterReadiness => 1f - Mathf.Clamp01(flutterCooldownLeft / flutterCooldown);

        private static float SpeedScale => Traits.Get(Stat.FlySpeed);
        private static bool InputBlocked => GameSession.GameplayPaused || FlightInput.Suppressed;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            yaw = transform.eulerAngles.y;
        }

        private MothLife life;

        private void OnEnable()
        {
            LockCursor(true);
            if (life == null) life = FindAnyObjectByType<MothLife>();
            if (life != null) life.SetLocalMoth(transform, true);
        }

        private void OnDisable()
        {
            LockCursor(false);
            if (life != null) life.SetLocalMoth(transform, false);
        }

        /// <summary>A new adult life: stop at the pose, facing its direction, flutter ready.</summary>
        public void ResetForNewLife(Vector3 position, Quaternion rotation)
        {
            if (body == null) body = GetComponent<Rigidbody>();
            body.position = position;
            body.rotation = Quaternion.Euler(0f, rotation.eulerAngles.y, 0f);
            body.linearVelocity = Vector3.zero;
            transform.SetPositionAndRotation(position, body.rotation);
            yaw = rotation.eulerAngles.y;
            pitch = 0f;
            yawRate = 0f;
            bank = 0f;
            flutterTimeLeft = 0f;
            flutterCooldownLeft = 0f;
        }

        private void Update()
        {
            if (InputBlocked)
            {
                if (Cursor.lockState == CursorLockMode.Locked) LockCursor(false);
                flutterTimeLeft = 0f;
                UpdateModel();
                return;
            }

            if (FlightInput.ReleaseCursorPressed) LockCursor(false);
            else if (FlightInput.ClickPressed && Cursor.lockState != CursorLockMode.Locked) LockCursor(true);

            Vector2 look = FlightInput.MouseLookDelta * mouseSensitivity + FlightInput.StickLook * stickDegreesPerSecond * Time.deltaTime;
            float previousYaw = yaw;
            yaw += look.x;
            pitch = Mathf.Clamp(pitch + (invertY ? 1f : -1f) * look.y, minPitch, maxPitch);
            yawRate = Time.deltaTime > 0f ? Mathf.DeltaAngle(previousYaw, yaw) / Time.deltaTime : 0f;

            flutterTimeLeft = Mathf.Max(0f, flutterTimeLeft - Time.deltaTime);
            flutterCooldownLeft = Mathf.Max(0f, flutterCooldownLeft - Time.deltaTime);
            if (flutterCooldownLeft <= 0f && FlightInput.DartPressed)
            {
                flutterTimeLeft = flutterDuration;
                flutterCooldownLeft = flutterCooldown;
            }
            UpdateModel();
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
            float dt = Time.fixedDeltaTime;

            if (IsDarting)
            {
                Vector3 burst = look * Vector3.forward * flutterSpeed * SpeedScale;
                body.linearVelocity = Vector3.MoveTowards(body.linearVelocity, burst, acceleration * 3f * dt);
            }
            else
            {
                Vector2 move = FlightInput.Move;
                float vertical = FlightInput.Vertical;
                // Flat steering: pitch aims the flutter, but cruising keeps the moth level so it can thread stems.
                Quaternion heading = Quaternion.Euler(pitch * 0.35f, yaw, 0f);
                Vector3 target = (heading * new Vector3(move.x * strafeSpeed, 0f, move.y * cruiseSpeed)) * SpeedScale;
                target += Vector3.up * (Mathf.Abs(vertical) > 0.01f ? vertical * verticalSpeed : -sinkSpeed);
                bobPhase += dt * bobFrequency * 6.2831853f;
                target.y += Mathf.Sin(bobPhase) * bobAmplitude * bobFrequency;

                bool hasInput = move.sqrMagnitude > 0.01f || Mathf.Abs(vertical) > 0.01f;
                body.linearVelocity = Vector3.MoveTowards(body.linearVelocity, target, (hasInput ? acceleration * Traits.Get(Stat.TurnSpeed) : hoverBrake) * dt);
            }
            KeepInsideArena();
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

        private void UpdateModel()
        {
            if (model == null) return;
            float strafe = InputBlocked ? 0f : FlightInput.Move.x;
            float targetBank = -Mathf.Clamp(strafe + yawRate / 240f, -1f, 1f) * maxBankDegrees;
            bank = Mathf.Lerp(bank, targetBank, 1f - Mathf.Exp(-bankResponsiveness * Time.deltaTime));
            model.localRotation = Quaternion.Euler(pitch * 0.5f, 0f, bank);
        }

        private static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
