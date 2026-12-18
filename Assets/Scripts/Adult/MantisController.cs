using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// The adult praying mantis body: a slow walk, short hops, and a sinking glide only with gliding wings, all decided by
    /// Core's <see cref="MantisLocomotion"/> with the numbers in <see cref="MantisSettings"/> and the worn parts.
    /// Split so the host can own it: the machine that <see cref="Simulates"/> (the host, or an offline test body) moves the
    /// Rigidbody from the latest <see cref="MantisIntent"/>; the machine that <see cref="ReadsInput"/> (the owner) reads the
    /// stick, look and hop from <see cref="FlightInput"/> into <see cref="LocalIntent"/> and keeps the camera's look.
    /// The network glue carries intents from owner to host and the pose back. While <see cref="Rooted"/> (a grab winding
    /// up or holding) the mantis can turn but not walk. Same arena walls as the flyers; the floor is the ground collider
    /// under it, or <c>floorHeight</c> where there is none (the Arena's flat clearing).
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class MantisController : MonoBehaviour, IChaseTarget, IChaseRig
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
        private PartBuild build;
        private MantisIntent intent;
        private bool hopQueued;
        private float facing;
        private float lookYaw;
        private float pitch;
        private Vector3 lastPosition;
        private Vector3 observedVelocity;
        private float bodyLength = -1f;

        /// <summary>This machine moves the body (host or offline).</summary>
        public bool Simulates { get; private set; }

        /// <summary>This machine's player drives the body (the owner or offline).</summary>
        public bool ReadsInput { get; private set; }

        /// <summary>The intent read from input this frame. The hop is true only on the frame it was pressed.</summary>
        public MantisIntent LocalIntent { get; private set; }

        /// <summary>Set by the grab: no walking during a wind-up or a hold.</summary>
        public bool Rooted { get; set; }

        public MantisLocomotion Locomotion => locomotion ??= new MantisLocomotion(MantisSettings.Load().Tuning.Move, Build);
        public PartBuild Build => build ??= PartsEvolutionService.DefaultBuild(SpeciesId.PrayingMantis);

        public Quaternion LookRotation => Quaternion.Euler(pitch, ReadsInput ? lookYaw : Facing, 0f);
        public float Bank => 0f;
        public bool IsDarting => false;
        public Vector3 Velocity => Simulates && body != null ? body.linearVelocity : observedVelocity;

        /// <summary>Metres per second for camouflage: ground speed while walking, full speed in the air.</summary>
        public float Speed
        {
            get
            {
                Vector3 v = Velocity;
                if (Locomotion.IsAirborne) return v.magnitude;
                return new Vector2(v.x, v.z).magnitude;
            }
        }

        /// <summary>The direction the body faces, in degrees.</summary>
        public float Facing => Simulates ? facing : transform.eulerAngles.y;

        private static bool InputBlocked => GameSession.GameplayPaused || FlightInput.Suppressed;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.useGravity = false;
            body.constraints = RigidbodyConstraints.FreezeRotation;
            facing = lookYaw = transform.eulerAngles.y;
            lastPosition = transform.position;
        }

        private void OnEnable()
        {
            if (offlineControl) Configure(true, true);
        }

        private void OnDisable()
        {
            if (ReadsInput) LockCursor(false);
        }

        /// <summary>The close mantis camera from <see cref="MantisSettings"/>, sized to this body's length.</summary>
        public bool TryGetRig(out ChaseRig rig)
        {
            if (bodyLength < 0f) bodyLength = MeasureBodyLength();
            rig = MantisSettings.Load().Camera.Rig(bodyLength);
            return true;
        }

        // Head to abdomen tip along the body's forward axis (antennae, wings and legs left out, as a body length is
        // measured); every visible mesh when the body parts are not found; 0 when it has none yet.
        private float MeasureBodyLength()
        {
            float core = Measure(true);
            return core > 0f ? core : Measure(false);
        }

        private static bool IsBodyPart(string name) => name == "Head" || name == "Thorax" || name == "Abdomen";

        private float Measure(bool bodyOnly)
        {
            float min = float.MaxValue, max = float.MinValue;
            foreach (MeshFilter filter in GetComponentsInChildren<MeshFilter>())
            {
                if (filter.sharedMesh == null || !filter.TryGetComponent(out Renderer r) || r is ParticleSystemRenderer) continue;
                if (bodyOnly && !IsBodyPart(filter.name) && !IsBodyPart(filter.transform.parent != null ? filter.transform.parent.name : "")) continue;
                Bounds b = filter.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? b.min.x : b.max.x, (i & 2) == 0 ? b.min.y : b.max.y, (i & 4) == 0 ? b.min.z : b.max.z);
                    float z = transform.InverseTransformPoint(filter.transform.TransformPoint(corner)).z;
                    min = Mathf.Min(min, z);
                    max = Mathf.Max(max, z);
                }
            }
            return max > min ? max - min : 0f;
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

        /// <summary>Swaps the worn parts: hop, glide and turn rate follow them. Returns the body to the ground state.</summary>
        public void SetBuild(PartBuild worn)
        {
            build = worn;
            bodyLength = -1f; // the parts change the body's length; measure again

            Locomotion.SetBuild(Build);
        }

        /// <summary>The latest intent from the player who drives this body. A hop press is kept until the next physics step.</summary>
        public void Drive(in MantisIntent next)
        {
            intent = next;
            if (next.HopPressed) hopQueued = true;
        }

        /// <summary>A new life or round: stand at the pose, facing its direction, with the hop ready.</summary>
        public void ResetForNewLife(Vector3 position, Quaternion rotation)
        {
            float yaw = rotation.eulerAngles.y;
            lookYaw = facing = yaw;
            pitch = 0f;
            hopQueued = false;
            intent = new MantisIntent(Vector2.zero, yaw, false, false);
            Locomotion.SetBuild(Build);
            if (!Simulates) return;
            body.position = position;
            body.rotation = Quaternion.Euler(0f, yaw, 0f);
            body.linearVelocity = Vector3.zero;
            transform.SetPositionAndRotation(position, body.rotation);
        }

        /// <summary>Moves the walls, such as to a generated marsh's terrarium glass.</summary>
        public void SetArenaHalfSize(Vector2 halfSize) => arenaHalfSize = halfSize;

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
            LocalIntent = new MantisIntent(FlightInput.Move, lookYaw, FlightInput.HopPressed, FlightInput.GlideHeld);
        }

        private void FixedUpdate()
        {
            if (!Simulates) return;
            float dt = Time.fixedDeltaTime;
            MantisIntent now = new MantisIntent(intent.Move, intent.Yaw, hopQueued && !Rooted, intent.GlideHeld).Sanitized();
            hopQueued = false;

            float floor = MantisGround.FloorUnder(body.position, transform, groundLayers, floorHeight, floorHits);
            MantisLocomotion move = Locomotion;
            move.Tick(dt, Rooted ? 0f : now.MoveMagnitude, now.HopPressed, now.GlideHeld,
                MantisGround.Grounded(body.position.y, floor, groundProbe));
            facing = MantisBodyMotion.TurnToward(facing, now.Yaw, move.TurnRateDegrees * dt);
            body.MoveRotation(Quaternion.Euler(0f, facing, 0f));
            body.linearVelocity = MantisBodyMotion.Velocity(move, now, Rooted);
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
