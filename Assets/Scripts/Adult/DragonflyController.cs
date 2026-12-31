using System;
using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Arcade flight for the adult dragonfly. The player aims with the mouse or right stick and
    /// moves relative to where they look: forward, back, strafe, climb and drop. With no input the
    /// dragonfly brakes to a hover, like the real thing. Double Dash: two quick dashes along the aim line that come
    /// back one at a time, so it can dash in and dash out (numbers in the dragonfly's <see cref="SpeciesCombatProfile"/>).
    /// A focused strike (<see cref="CompoundEyeFocus"/>) flies a straight line to an intercept point, and hanging still
    /// over a surface perches it (<see cref="DragonflyPerch"/>) to rest.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class DragonflyController : MonoBehaviour, IChaseTarget, IAbilityFlyer
    {
        [Header("Speed")]
        [SerializeField] private float cruiseSpeed = 9f;
        [SerializeField] private float strafeSpeed = 7f;
        [SerializeField] private float verticalSpeed = 6f;
        [SerializeField] private float acceleration = 30f;
        [Tooltip("How fast the dragonfly brakes to a hover when there is no input.")]
        [SerializeField] private float hoverBrake = 18f;

        [Header("Thermal glide")]
        [Tooltip("At or below this speed, Thermal Glide treats the dragonfly as hovering or gliding.")]
        [SerializeField] private float glideSpeed = 3.5f;
        [Tooltip("How much faster dash charges come back while Thermal Glide is gliding.")]
        [SerializeField] private float glideDartRechargeScale = 2.2f;

        [Header("Intercept dash")]
        [SerializeField] private float interceptDashSpeed = 34f;
        [Tooltip("Metres flown past the intercept point while braking, so the legs sweep through it.")]
        [SerializeField] private float interceptOvershoot = 2f;
        [SerializeField] private float maxInterceptDistance = 26f;
        [SerializeField] private float maxInterceptSeconds = 0.8f;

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
        private float bank;
        private FlightAbilities abilities;
        private bool wasDashing;
        private readonly WeatherLookup weather = new WeatherLookup();
        private const float LiftOffSpeed = 3f;
        private const float MinInterceptPace = 0.2f;
        private DragonflyPerch perch;
        private DragonflyStamina stamina;
        private CompoundEyeFocus focus;
        private DragonflyAnimator animator;
        private GrabbedPin pin;
        private InterceptDash intercept;
        private Vector3 interceptDirection;
        private double interceptFlownAt = double.NegativeInfinity;
        private bool liftingOff;
        private float perchLevel;

        /// <summary>Where the player is aiming. The camera and aim assist use this.</summary>
        public Quaternion LookRotation => Quaternion.Euler(pitch, yaw, 0f);
        public Vector3 Velocity => body.linearVelocity;
        public bool IsDarting => Abilities.IsDashing;
        public FlightAbilities Abilities => abilities ??= new FlightAbilities(SpeciesId.Dragonfly);
        public bool IsFlownHere => isActiveAndEnabled;
        /// <summary>Hovering or moving slowly enough for Thermal Glide. Not true during a dart.</summary>
        public bool IsGliding => !IsDarting && body != null && body.linearVelocity.sqrMagnitude <= glideSpeed * glideSpeed;
        /// <summary>The speed used to work out intercept points for the lead indicator.</summary>
        public float InterceptSpeed => cruiseSpeed * SpeedScale;
        /// <summary>How fast an intercept dash flies right now.</summary>
        public float InterceptDashSpeed => interceptDashSpeed * SpeedScale * Abilities.SpeedScale;
        /// <summary>True when an intercept dash from here gets as far as <paramref name="point"/> before it runs out.</summary>
        public bool InInterceptReach(Vector3 point)
        {
            float reach = InterceptReach;
            return (point - body.position).sqrMagnitude <= reach * reach;
        }
        private float InterceptReach => Mathf.Min(maxInterceptDistance, InterceptDashSpeed * maxInterceptSeconds);
        /// <summary>
        /// On an intercept, up to the moment its last bit of motion has been flown and checked for prey. A step's motion is
        /// only seen in the next one, so this outlasts the dash itself by one physics step.
        /// </summary>
        public bool IsIntercepting => intercept.IsActive || Time.fixedTimeAsDouble - interceptFlownAt < Time.fixedDeltaTime * 1.5;
        /// <summary>Where the legs reach: along the line of an intercept, otherwise where the player looks.</summary>
        public Vector3 StrikeDirection => IsIntercepting ? interceptDirection : LookRotation * Vector3.forward;
        /// <summary>An intercept flew its whole line, whether or not it caught anything. Not raised for one broken off.</summary>
        public event Action InterceptFlown;
        public bool IsPerched => perch != null && perch.IsPerched;
        /// <summary>Which way the last perch faces, in the world. Only known where the dragonfly is flown.</summary>
        public Vector3 PerchNormal => perch != null ? perch.Normal : Vector3.up;
        /// <summary>The last perch was a reed's tip.</summary>
        public bool IsPerchTip => perch != null && perch.IsTip;
        public bool IsFocusing => focus != null && focus.IsFocused;
        /// <summary>True when an intercept dash would start now.</summary>
        public bool CanIntercept =>
            !IsIntercepting && !Abilities.IsDashing && !InputBlocked && !HuskBursting && !IsHeldFast && InterceptDashSpeed > 1f;
        private static bool HuskBursting => RunState.Instance != null && RunState.Instance.HuskBurstActive;

        // Stuck in a hazard plant, or pinned in another bug's grip.
        private bool IsHeldFast
        {
            get
            {
                if (Abilities.HazardHeld) return true;
                if (pin == null) TryGetComponent(out pin);
                return pin != null && pin.IsHolding;
            }
        }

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
            perch = new DragonflyPerch(transform);
            stamina = DragonflyStamina.Ensure(gameObject);
            focus = CompoundEyeFocus.Ensure(gameObject);
            LifeGrowth.Ensure(gameObject);
            MorphLook.Ensure(gameObject);
            animator = DragonflyAnimator.Ensure(gameObject);
        }

        /// <summary>
        /// Dashes straight at <paramref name="point"/>. The direction is fixed now, so the flight meets what was predicted.
        /// Not a dart: it spends no dash charge and gives no dodge window.
        /// </summary>
        public bool TryIntercept(Vector3 point)
        {
            if (!CanIntercept) return false;
            Vector3 to = point - body.position;
            float distance = to.magnitude;
            interceptDirection = distance > 0.001f ? to / distance : LookRotation * Vector3.forward;
            intercept = new InterceptDash(Mathf.Min(distance, InterceptReach), InterceptDashSpeed, interceptOvershoot);
            perch.TakeOff();
            return IsIntercepting;
        }

        private static float SpeedScale => Traits.Get(Stat.FlySpeed);

        /// <summary>No flying while dead, between generations, during a fade, or while a full-screen menu is up.</summary>
        private static bool InputBlocked => GameSession.GameplayPaused || FlightInput.Suppressed;

        private void OnEnable() => LockCursor(true);
        private void OnDisable()
        {
            EndIntercept();
            LockCursor(false);
        }

        /// <summary>Breaks off an intercept, or drops one that has just been flown.</summary>
        private void EndIntercept()
        {
            intercept = default;
            interceptFlownAt = double.NegativeInfinity;
        }

        private void Update()
        {
            if (InputBlocked)
            {
                // Free the mouse for the evolution and end screens.
                if (Cursor.lockState == CursorLockMode.Locked) LockCursor(false);
                Abilities.Halt();
                EndIntercept();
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

            float rechargeRate = IsGliding && Traits.HasHook(MutationHook.ThermalGlide) ? glideDartRechargeScale : 1f;
            Abilities.Tick(Time.deltaTime, Traits.Get(Stat.DartCooldown), rechargeRate);
            // Dash straight along the aim line: this is the "strike" that closes the gap on prey.
            // It breaks off an intercept, so a committed hunter can still dodge.
            if (FlightInput.DartPressed && Abilities.TryDash(LookRotation * Vector3.forward))
            {
                EndIntercept();
                perch.TakeOff();
            }

            UpdateBank();
        }

        private void FixedUpdate()
        {
            if (InputBlocked)
            {
                EndIntercept();
                body.linearVelocity = Vector3.zero;
                return;
            }

            Quaternion look = LookRotation;
            body.MoveRotation(Quaternion.Euler(0f, yaw, 0f));

            if (ApplyHuskBurst()) return;

            bool heldFast = IsHeldFast;
            if (heldFast)
            {
                EndIntercept();
                perch.TakeOff();
            }

            Vector3 target;
            bool intercepting = intercept.IsActive;
            bool dashing = Abilities.IsDashing;
            if (intercepting)
            {
                perch.TakeOff();
                // No steering: the prediction only holds for a ballistic flight. Dust or a sundew slows it along the line,
                // but never to a standstill that would not end.
                float pace = Mathf.Max(MinInterceptPace, InterceptDashSpeed / intercept.Speed);
                body.linearVelocity = interceptDirection * (intercept.Step(Time.fixedDeltaTime * pace) / Time.fixedDeltaTime);
                if (!intercept.IsActive)
                {
                    interceptFlownAt = Time.fixedTimeAsDouble;
                    InterceptFlown?.Invoke();
                }
            }
            else if (dashing)
            {
                perch.TakeOff();
                body.linearVelocity = Abilities.DashVelocity(body.linearVelocity, SpeedScale, Time.fixedDeltaTime);
            }
            else
            {
                if (wasDashing) body.linearVelocity = Abilities.EndDash(body.linearVelocity);
                Vector2 move = InputBlocked ? Vector2.zero : FlightInput.Move;
                float vertical = InputBlocked ? 0f : FlightInput.Vertical;
                // Wind nudges a dragonfly least of all; rain leaves its speed alone (the rule lives in FlightWeather).
                FlightWeather conditions = weather.FlightWeatherFor(SpeciesId.Dragonfly, body.position);
                target = (look * new Vector3(move.x * strafeSpeed, 0f, move.y * cruiseSpeed)
                          + Vector3.up * vertical * verticalSpeed) * SpeedScale * Abilities.SpeedScale * conditions.SpeedMultiplier
                         + conditions.Drift;

                bool hasInput = move.sqrMagnitude > 0.01f || Mathf.Abs(vertical) > 0.01f;
                float airSpeed = (body.linearVelocity - conditions.Drift).magnitude;
                if (!heldFast && perch.Tick(body, airSpeed, hasInput, minHeight, Time.fixedDeltaTime))
                {
                    // Down on a perch: no wind and no minimum height until it takes off again.
                    body.linearVelocity = perch.HoldVelocity(body.position, Time.fixedDeltaTime);
                    liftingOff = true;
                    wasDashing = false;
                    return;
                }
                // TurnSpeed (parts) is how quickly the velocity swings to a new heading: wide turns with Speedy Wings.
                float rate = hasInput ? acceleration * Traits.Get(Stat.TurnSpeed) : hoverBrake;
                body.linearVelocity = Vector3.MoveTowards(body.linearVelocity, target, rate * Time.fixedDeltaTime);
            }
            // An intercept that ran its course has already braked; one that was cut short still has to.
            wasDashing = dashing || intercept.IsActive;

            // Low flight stays impossible except on a perch: climb back up after leaving one.
            if (liftingOff && body.position.y >= minHeight) liftingOff = false;
            if (liftingOff && !intercepting && !heldFast)
            {
                Vector3 lifted = body.linearVelocity;
                lifted.y = Mathf.Max(lifted.y, LiftOffSpeed);
                body.linearVelocity = lifted;
            }

            KeepInsideArena();
        }

        private bool ApplyHuskBurst()
        {
            RunState run = RunState.Instance;
            if (run == null || !run.HuskBurstActive) return false;
            EndIntercept();
            perch.TakeOff();
            Vector3 dir = run.HuskBurstDirection;
            if (dir.sqrMagnitude < 0.01f) dir = LookRotation * Vector3.forward;
            body.linearVelocity = dir * huskBurstSpeed;
            KeepInsideArena();
            return true;
        }

        /// <summary>A respawn in the shared marsh: stop dead at the new pose, facing its direction, with both dashes ready.</summary>
        public void ResetForNewLife(Vector3 position, Quaternion rotation)
        {
            body.position = position;
            body.rotation = Quaternion.Euler(0f, rotation.eulerAngles.y, 0f);
            body.linearVelocity = Vector3.zero;
            yaw = rotation.eulerAngles.y;
            pitch = 0f;
            yawRate = 0f;
            bank = 0f;
            Abilities.Reset();
            wasDashing = false;
            EndIntercept();
            liftingOff = false;
            perchLevel = 0f;
            if (perch != null) perch.TakeOff();
            if (stamina != null) stamina.ResetForNewLife();
            if (focus != null) focus.Cancel();
            if (animator != null) animator.ResetForNewLife();
        }

        /// <summary>Small steering nudge, in degrees, used by aim assist.</summary>
        public void NudgeLook(float yawDegrees, float pitchDegrees)
        {
            yaw += yawDegrees;
            pitch = Mathf.Clamp(pitch + pitchDegrees, minPitch, maxPitch);
        }

        /// <summary>Moves the flight box's walls, such as to a generated marsh's terrarium glass.</summary>
        public void SetArenaHalfSize(Vector2 halfSize) => arenaHalfSize = halfSize;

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
            float targetBank = IsPerched ? 0f : -Mathf.Clamp(strafe * strafeBankWeight + yawRate / 300f, -1f, 1f) * maxBankDegrees;
            float ease = 1f - Mathf.Exp(-bankResponsiveness * Time.deltaTime);
            bank = Mathf.Lerp(bank, targetBank, ease);
            // A perched body sits level whatever the eyes are looking at.
            perchLevel = Mathf.Lerp(perchLevel, IsPerched ? 1f : 0f, ease);
            model.localRotation = Quaternion.Euler(pitch * (1f - perchLevel), 0f, bank);
        }

        private static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
