using System;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// The adult praying mantis body: a quick walk, a sprint, a slow stalk, an explosive pounce, and a sinking glide only with gliding
    /// wings, all decided by Core's <see cref="MantisLocomotion"/> with the numbers in <see cref="MantisSettings"/> and the
    /// worn parts. A grab with prey in reach lunges the body a short snap toward it (<see cref="Lunge"/>).
    /// Split so the host can own it: the machine that <see cref="Simulates"/> (the host, or an offline test body) moves the
    /// Rigidbody from the latest <see cref="MantisIntent"/>; the machine that <see cref="ReadsInput"/> (the owner) reads the
    /// stick, look, sprint, stalk and pounce from <see cref="FlightInput"/> into <see cref="LocalIntent"/> and keeps the camera's look.
    /// The network glue carries intents from owner to host and the pose back. While <see cref="Rooted"/> (a grab winding
    /// up or holding) the mantis can turn but not walk. Same arena walls as the flyers; the floor is the ground collider
    /// under it, or <c>floorHeight</c> where there is none (the Arena's flat clearing).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class MantisController : MonoBehaviour, IChaseTarget, IChaseRig, IChaseBurst
    {
        [Header("Look")]
        [SerializeField] private float mouseSensitivity = 0.14f;
        [SerializeField] private float stickDegreesPerSecond = 240f;
        [SerializeField] private bool invertY;
        [SerializeField] private float minPitch = -45f;
        [SerializeField] private float maxPitch = 45f;

        [Header("Ground")]
        [Tooltip("Layers the mantis can stand on.")]
        [SerializeField] private LayerMask groundLayers = ~0;
        [Tooltip("How far below the feet, in metres, still counts as standing.")]
        [SerializeField] private float groundProbe = 0.15f;
        [Tooltip("The ground wherever no collider is under the feet (the Arena's flat clearing). Over a ground collider, " +
                 "that collider is the floor, even below this height (the marsh).")]
        [SerializeField] private float floorHeight;

        [Header("Arena")]
        [SerializeField] private Vector2 arenaHalfSize = new Vector2(45f, 45f);
        [SerializeField] private float maxHeight = 12f;

        [Header("Offline")]
        [Tooltip("Read input and move this body without a network session, for a quick single-player test.")]
        [SerializeField] private bool offlineControl;

        private readonly RaycastHit[] floorHits = new RaycastHit[8];

        private Rigidbody body;
        private MantisLocomotion locomotion;
        private MantisTuning tuning;
        private PartBuild build;
        private MantisIntent intent;
        private bool hopQueued;
        private float facing;
        private float lookYaw;
        private float pitch;
        private Vector3 lastPosition;
        private Vector3 observedVelocity;
        private CreatureSize size;
        private CreatureSize Size => size != null ? size : size = CreatureSize.Ensure(gameObject);
        private Vector3 lungeVelocity;
        private float lungeYaw;
        private float lungeLeft;
        private PhysicsMaterial slick;
        private MantisFootprint footprint;
        private float commandedSpeed;
        private float pounceKickUntil = -1f;

        /// <summary>This machine moves the body (host or offline).</summary>
        public bool Simulates { get; private set; }

        /// <summary>This machine's player drives the body (the owner or offline).</summary>
        public bool ReadsInput { get; private set; }

        /// <summary>The intent read from input this frame. The hop is true only on the frame it was pressed.</summary>
        public MantisIntent LocalIntent { get; private set; }

        /// <summary>Set by the grab: no walking during a wind-up or a hold.</summary>
        public bool Rooted { get; set; }

        /// <summary>
        /// Host: asked when a pounce that can leap (<see cref="MantisLocomotion.CanPounce"/>) is pressed while
        /// <see cref="Rooted"/>. The grab lets go of what it holds and answers true, so the same press pounces away; false
        /// (a wind-up) leaves the mantis rooted. A pounce still cooling down is never asked about: it keeps the hold.
        /// </summary>
        public Func<bool> LetGoToPounce { get; set; }

        public MantisLocomotion Locomotion => locomotion ??= new MantisLocomotion(tuning.Move, Build);
        public PartBuild Build => build ??= PartsEvolutionService.DefaultBuild(SpeciesId.PrayingMantis);

        public Quaternion LookRotation => Quaternion.Euler(pitch, ReadsInput ? lookYaw : Facing, 0f);
        public float Bank => 0f;
        public bool IsDarting => false;

        /// <summary>True while this machine's player holds sprint and moves (the camera's wider view).</summary>
        public bool IsSprinting => ReadsInput && LocalIntent.SprintHeld && !LocalIntent.StalkHeld && LocalIntent.MoveMagnitude > 0.1f && !Locomotion.IsAirborne;

        /// <summary>True while this machine's player creeps slowly enough to keep its cover, by the stalk key or a gentle stick.</summary>
        public bool IsStalking
        {
            get
            {
                float push = LocalIntent.MoveMagnitude;
                if (!ReadsInput || push <= 0f || Locomotion.IsAirborne) return false;
                return LocalIntent.StalkHeld || (!LocalIntent.SprintHeld && push * tuning.Move.WalkSpeed <= tuning.Camouflage.StalkSpeed);
            }
        }

        /// <summary>True from a pounce's take-off until shortly after, on every machine (<see cref="ShowPounce"/>).</summary>
        public bool IsPouncing => Time.time < pounceKickUntil;
        public Vector3 Velocity => Simulates && body != null ? body.linearVelocity : observedVelocity;

        /// <summary>Host: metres per second for camouflage, from what this machine told the body to do (<see cref="MantisBodyMotion.CoverSpeed"/>).</summary>
        public float CoverSpeed => MantisBodyMotion.CoverSpeed(Locomotion.IsAirborne, commandedSpeed, Velocity);

        /// <summary>The direction the body faces, in degrees.</summary>
        public float Facing => Simulates ? facing : transform.eulerAngles.y;

        private static bool InputBlocked => GameSession.GameplayPaused || FlightInput.Suppressed;

        private void Awake()
        {
            tuning = MantisSettings.Load().Tuning;
            body = GetComponent<Rigidbody>();
            body.useGravity = false;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            // Every step sets the speed outright; friction would only take back most of a slow stalk.
            slick = new PhysicsMaterial("MantisFeet")
            {
                dynamicFriction = 0f,
                staticFriction = 0f,
                frictionCombine = PhysicsMaterialCombine.Minimum,
            };
            if (TryGetComponent(out CapsuleCollider capsule))
            {
                capsule.sharedMaterial = slick;
                footprint = MantisFootprint.Of(capsule);
            }
            facing = lookYaw = transform.eulerAngles.y;
            lastPosition = transform.position;
            LifeGrowth.Ensure(gameObject);
            MorphLook.Ensure(gameObject);
        }

        private void OnEnable()
        {
            if (offlineControl) Configure(true, true);
        }

        private void OnDisable()
        {
            if (ReadsInput) LockCursor(false);
        }

        private void OnDestroy() => Destroy(slick);

        /// <summary>
        /// The close mantis camera from <see cref="MantisSettings"/>, sized to this body: the species model's length, scaled
        /// by how far it has grown (<see cref="CreatureFraming.RigLength"/>).
        /// </summary>
        public bool TryGetRig(out ChaseRig rig)
        {
            MantisCameraTuning tuning = MantisSettings.Load().Camera;
            rig = tuning.Rig(CreatureFraming.RigLength(Size.SpeciesLength, Size.Length, tuning.FallbackBodyLength));
            return true;
        }

        /// <summary>Who moves and who steers this body on this machine. The network glue calls it on spawn.</summary>
        public void Configure(bool simulates, bool readsInput)
        {
            Simulates = simulates;
            ReadsInput = readsInput;
            body.isKinematic = !simulates;
            body.interpolation = simulates ? RigidbodyInterpolation.Interpolate : RigidbodyInterpolation.None;
            if (readsInput) LockCursor(true);
        }

        /// <summary>Swaps the parts behind its stats: hop, glide and turn rate follow them. Returns the body to the ground state.</summary>
        public void SetBuild(PartBuild worn)
        {
            build = worn;
            Locomotion.SetBuild(Build);
        }

        /// <summary>
        /// The latest intent from the player who drives this body. A hop press is kept until the next physics step.
        /// <paramref name="mayLetGo"/>: a hop pressed now may let go of held prey (<see cref="LetGoToPounce"/>).
        /// </summary>
        public void Drive(in MantisIntent next, bool mayLetGo = true)
        {
            intent = next;
            if (!next.HopPressed) return;
            hopQueued = true;
            if (mayLetGo && Rooted && Locomotion.CanPounce && LetGoToPounce != null && LetGoToPounce()) Rooted = false;
        }

        /// <summary>A new life or round: stand at the pose, facing its direction, with the hop ready.</summary>
        public void ResetForNewLife(Vector3 position, Quaternion rotation)
        {
            float yaw = rotation.eulerAngles.y;
            lookYaw = facing = yaw;
            pitch = 0f;
            hopQueued = false;
            lungeLeft = 0f;
            commandedSpeed = 0f;
            pounceKickUntil = -1f;
            intent = new MantisIntent(Vector2.zero, yaw, false, false);
            Locomotion.SetBuild(Build);
            if (!Simulates) return;
            body.position = position;
            body.rotation = Quaternion.Euler(0f, yaw, 0f);
            body.linearVelocity = Vector3.zero;
            transform.SetPositionAndRotation(position, body.rotation);
        }

        /// <summary>
        /// Host: a grab started with prey <paramref name="preyDistance"/> metres away toward <paramref name="preyPosition"/>
        /// and the forelegs reaching <paramref name="reach"/>: snap a short way toward it (<see cref="MantisLunge"/>), even
        /// while rooted. Nothing happens when it is already close or out of reach.
        /// </summary>
        public void Lunge(Vector3 preyPosition, float preyDistance, float reach)
        {
            if (!Simulates) return;
            float distance = MantisLunge.Distance(preyDistance, reach);
            Vector3 to = preyPosition - body.position;
            to.y = 0f;
            if (distance <= 0f || to.sqrMagnitude < 1e-6f) return;
            Vector3 dir = to.normalized;
            lungeVelocity = dir * MantisLunge.Speed(distance);
            lungeYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            lungeLeft = MantisLunge.Duration;
        }

        /// <summary>Moves the walls, such as to a generated marsh's terrarium glass.</summary>
        public void SetArenaHalfSize(Vector2 halfSize) => arenaHalfSize = halfSize;

        /// <summary>
        /// The mantis just leapt: the camera kick and its tells play. The machine that moves the body calls it at take-off;
        /// elsewhere the network glue does, from the pounce cooldown the host shares.
        /// </summary>
        public void ShowPounce() => pounceKickUntil = Time.time + ChaseFovKick.PounceHoldSeconds;

        private void Update()
        {
            if (!Simulates && Time.deltaTime > 0f)
            {
                Vector3 position = transform.position;
                observedVelocity = (position - lastPosition) / Time.deltaTime;
                lastPosition = position;
            }
            if (!ReadsInput) return;
            ReadInput();
            if (Simulates) Drive(LocalIntent);
        }

        private void ReadInput()
        {
            if (InputBlocked)
            {
                if (Cursor.lockState == CursorLockMode.Locked) LockCursor(false);
                LocalIntent = new MantisIntent(Vector2.zero, lookYaw, false, false);
                return;
            }

            if (FlightInput.ReleaseCursorPressed) LockCursor(false);
            else if (FlightInput.ClickPressed && Cursor.lockState != CursorLockMode.Locked) LockCursor(true);

            Vector2 look = FlightInput.MouseLookDelta * mouseSensitivity + FlightInput.StickLook * stickDegreesPerSecond * Time.deltaTime;
            lookYaw = Mathf.Repeat(lookYaw + look.x, 360f);
            pitch = Mathf.Clamp(pitch + (invertY ? 1f : -1f) * look.y, minPitch, maxPitch);
            LocalIntent = new MantisIntent(FlightInput.Move, lookYaw, FlightInput.HopPressed, FlightInput.GlideHeld,
                FlightInput.SprintHeld, FlightInput.StalkHeld);
        }

        private void FixedUpdate()
        {
            if (!Simulates) return;
            float dt = Time.fixedDeltaTime;
            MantisIntent now = new MantisIntent(intent.Move, intent.Yaw, hopQueued && !Rooted, intent.GlideHeld, intent.SprintHeld, intent.StalkHeld).Sanitized();
            hopQueued = false;

            float floor = MantisGround.FloorUnder(body.position, transform, groundLayers, floorHeight, floorHits);
            float rest = MantisGround.RestHeight(body.position, facing, footprint, floor, transform, groundLayers, floorHits);
            MantisLocomotion move = Locomotion;
            move.NoteFloorGap(body.position.y - rest);
            bool wasPouncing = move.IsPouncing;
            move.Tick(dt, Rooted ? 0f : now.MoveMagnitude, now.HopPressed, now.GlideHeld,
                MantisGround.Grounded(body.position.y, rest, groundProbe), now.SprintHeld && !Rooted, now.StalkHeld);
            if (move.IsPouncing && !wasPouncing) ShowPounce();
            Vector3 velocity = MantisBodyMotion.Velocity(move, now, Rooted);
            if (lungeLeft > 0f)
            {
                // The lunge-snap overrides the walk (and the root) for its few frames, and turns the head onto the prey.
                lungeLeft -= dt;
                float vertical = move.IsAirborne ? velocity.y : -MantisBodyMotion.GroundStick;
                velocity = new Vector3(lungeVelocity.x, vertical, lungeVelocity.z);
                facing = MantisBodyMotion.TurnToward(facing, lungeYaw, MantisLunge.MaxTurnDegrees * dt / MantisLunge.Duration);
            }
            else
            {
                facing = MantisBodyMotion.TurnToward(facing, now.Yaw, move.TurnRateDegrees * dt);
            }
            commandedSpeed = new Vector2(velocity.x, velocity.z).magnitude;
            body.MoveRotation(Quaternion.Euler(0f, facing, 0f));
            body.linearVelocity = velocity;
            KeepInsideArena(floor);
        }

        private void KeepInsideArena(float floor)
        {
            Vector3 p = body.position;
            Vector3 v = body.linearVelocity;
            if (p.y < floor)
            {
                body.position = new Vector3(p.x, floor, p.z);
                if (v.y < 0f) v.y = 0f;
            }
            if (p.y > maxHeight && v.y > 0f) v.y = 0f;
            if (Mathf.Abs(p.x) > arenaHalfSize.x && Mathf.Sign(v.x) == Mathf.Sign(p.x)) v.x = 0f;
            if (Mathf.Abs(p.z) > arenaHalfSize.y && Mathf.Sign(v.z) == Mathf.Sign(p.z)) v.z = 0f;
            body.linearVelocity = v;
        }

        private static void LockCursor(bool locked)
        {
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }
    }
}
