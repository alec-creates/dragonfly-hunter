using System;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Nymph
{
    /// <summary>
    /// The mantis nymph: a wingless ambush hunter on the ground of the reeds, on camera-relative controls like the moth
    /// larva (W/A/S/D move relative to the orbiting <see cref="TopDownCamera"/> and it turns to face where it walks, Shift
    /// for a short scuttle). Standing still fills its camouflage, faster to hide in the
    /// reeds; Strike snaps the forelegs shut on small prey in front of the head (<see cref="MantisNymphHunt"/>). Prey that
    /// notices it scatters, so the way to eat is to freeze in the reeds and let prey wander close. Once grown it molts in
    /// the reeds (Interact, from the nymph HUD) into the adult mantis. A life body, so the live marsh places it.
    /// </summary>
    public class MantisNymphController : MonoBehaviour, ILifeBody
    {
        [SerializeField] private float crawlSpeed = 1.8f;
        [Tooltip("Degrees per second the nymph turns to face the way it walks.")]
        [SerializeField] private float steerDegreesPerSecond = 540f;
        [Tooltip("Metres per second squared it speeds up and slows down by: high, so it creeps and stops crisply.")]
        [SerializeField] private float acceleration = 18f;
        [SerializeField] private float scuttleSpeed = 4f;
        [SerializeField] private float scuttleDuration = 0.4f;
        [SerializeField] private float scuttleCooldown = 2.5f;
        [Tooltip("The reeds it lives in. It may wander this many metres past them to stalk prey.")]
        [SerializeField] private HabitatZone reeds;
        [SerializeField] private float roamMargin = 6f;
        [Tooltip("Height above the ground the nymph walks at. It follows the ground's rises and dips.")]
        [SerializeField] private float groundHeight = 0.02f;
        [Tooltip("Degrees the forelegs swing forward while a grab snaps shut.")]
        [SerializeField] private float grabSwingDegrees = 55f;

        private const float PreyRadius = 0.3f;
        // The ground probe starts this far above the point and looks this far down, for the nymph and its prey alike.
        private const float GroundProbeLift = 2f;
        private const float GroundProbeDepth = 6f;

        private readonly MantisNymphHunt hunt = new MantisNymphHunt();
        private readonly RaycastHit[] groundHits = new RaycastHit[8];
        private readonly Collider[] hits = new Collider[16];

        private Transform foreLeft;
        private Transform foreRight;
        private Quaternion foreLeftRest;
        private Quaternion foreRightRest;
        private Vector3 lastPosition;
        private float scuttleLeft;
        private float scuttleCooldownLeft;
        private Vector3 scuttleDirection;
        private Vector3 planarVelocity;
        private TopDownCamera follow;

        /// <summary>Any mantis nymph caught prey: the nymph and where the prey was. Hit feedback plays the eater's catch effect.</summary>
        public static event Action<Transform, Vector3> AnyPreyCaught;

        public MantisNymphHunt Hunt => hunt;
        public HabitatZone Reeds => reeds;
        /// <summary>Ground velocity this frame, in m/s.</summary>
        public Vector3 Velocity { get; private set; }
        public float ScuttleReadiness => 1f - Mathf.Clamp01(scuttleCooldownLeft / scuttleCooldown);

        /// <summary>The weather's multiplier on every spotting range (1 dry). The marsh glue points it at the live weather.</summary>
        public Func<float> RainMultiplier { get; set; }

        /// <summary>How far small prey notices this nymph right now: reeds, stillness and rain (<see cref="MantisNymphHunt.NoticeRange"/>).</summary>
        public float PreyNoticeRange => hunt.NoticeRange(RainMultiplier != null ? RainMultiplier() : 1f);

        /// <summary>How hard prey that has noticed this nymph scatters: 1 in plain sight, less while camouflaged (<see cref="MantisNymphHunt.PreyScatter"/>).</summary>
        public float PreyScatter => hunt.PreyScatter;

        /// <summary>Height of the ground the nymph walks on, without its walking offset.</summary>
        public float FloorY => transform.position.y - groundHeight;

        /// <summary>The scene's mantis nymph, found even while it is switched off. Treat an inactive one as absent (<see cref="IsInPlay"/>).</summary>
        public static MantisNymphController FindInScene() => FindAnyObjectByType<MantisNymphController>(FindObjectsInactive.Include);

        /// <summary>True for a nymph that is hunting right now; false while the player is something else.</summary>
        public static bool IsInPlay(MantisNymphController nymph) => nymph != null && nymph.isActiveAndEnabled;

        /// <summary>The reeds this nymph lives in. Set by whoever builds it.</summary>
        public void Configure(HabitatZone zone) => reeds = zone;

        private void Awake()
        {
            Transform model = transform.Find(MantisPlaceholderShape.ModelName);
            if (model == null) return;
            foreLeft = model.Find("ForelegL");
            foreRight = model.Find("ForelegR");
            if (foreLeft != null) foreLeftRest = foreLeft.localRotation;
            if (foreRight != null) foreRightRest = foreRight.localRotation;
            RigAnimator.Ensure<MantisNymphWalk>(gameObject, model);
        }

        public void BeginLife(Vector3 position, Quaternion rotation)
        {
            hunt.Reset();
            transform.SetPositionAndRotation(new Vector3(position.x, GroundUnder(position) + groundHeight, position.z),
                                             Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
            lastPosition = transform.position;
            Velocity = Vector3.zero;
            scuttleLeft = 0f;
            scuttleCooldownLeft = 0f;
            planarVelocity = Vector3.zero;
            PoseForelegs(false);
            follow = FindAnyObjectByType<TopDownCamera>(FindObjectsInactive.Include);
            if (follow != null)
                follow.SetTarget(transform, JuvenileView.HeightFor(SpeciesId.PrayingMantis), JuvenileView.DistanceBehindFor(SpeciesId.PrayingMantis));
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (GameSession.GameplayPaused || dt <= 0f)
            {
                Velocity = Vector3.zero;
                lastPosition = transform.position;
                return;
            }

            Move(dt);
            Vector3 p = transform.position;
            Vector3 moved = p - lastPosition;
            moved.y = 0f;
            Velocity = moved / dt;
            lastPosition = p;

            if (NymphInput.StrikePressed && hunt.TryStartGrab(Traits.Get(Stat.NymphStrikeReach), Traits.Get(Stat.NymphStrikeCooldown)))
            {
                if (RunState.Instance != null) RunState.Instance.RaiseFeedback(ThreatBeat.JawStrike);
            }
            if (hunt.Tick(dt, Velocity.magnitude, InReeds(p))) TryCatch();
            PoseForelegs(hunt.IsGrabbing);
        }

        // W walks where the camera looks and A / D strafe across it; the nymph turns to face its travel. A grab stops it dead.
        private void Move(float dt)
        {
            Vector3 wish = hunt.IsGrabbing ? Vector3.zero : JuvenileOrbit.MoveDirection(NymphInput.Move, TopDownCamera.MoveYaw(follow));

            scuttleLeft = Mathf.Max(0f, scuttleLeft - dt);
            scuttleCooldownLeft = Mathf.Max(0f, scuttleCooldownLeft - dt);
            if (scuttleCooldownLeft <= 0f && !hunt.IsGrabbing && NymphInput.DashPressed)
            {
                scuttleLeft = scuttleDuration;
                scuttleCooldownLeft = scuttleCooldown;
                scuttleDirection = wish.sqrMagnitude > 0.01f ? wish.normalized : transform.forward;
            }

            if (hunt.IsGrabbing) planarVelocity = Vector3.zero;
            else if (scuttleLeft > 0f) planarVelocity = scuttleDirection * scuttleSpeed;
            else planarVelocity = Vector3.MoveTowards(planarVelocity, wish * (crawlSpeed * Traits.Get(Stat.NymphSwimSpeed)), acceleration * dt);
            if (planarVelocity.sqrMagnitude > 0.0025f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(planarVelocity, Vector3.up), steerDegreesPerSecond * dt);

            Vector3 p = transform.position + planarVelocity * dt;
            if (reeds != null)
            {
                Vector3 centre = reeds.transform.position;
                Vector3 half = reeds.Size * 0.5f;
                p.x = Mathf.Clamp(p.x, centre.x - half.x - roamMargin, centre.x + half.x + roamMargin);
                p.z = Mathf.Clamp(p.z, centre.z - half.z - roamMargin, centre.z + half.z + roamMargin);
            }
            p.y = GroundUnder(p) + groundHeight;
            transform.position = p;
        }

        /// <summary>True inside the reeds' footprint, whatever the height.</summary>
        private bool InReeds(Vector3 p) => reeds != null && reeds.Contains(new Vector3(p.x, reeds.transform.position.y, p.z));

        /// <summary>The forelegs close: catch the nearest small prey inside the grab, if any.</summary>
        private void TryCatch()
        {
            Vector3 here = transform.position;
            Vector3 forward = transform.forward;
            int count = Physics.OverlapSphereNonAlloc(here, hunt.SearchRadius(PreyRadius), hits, ~0, QueryTriggerInteraction.Collide);
            Prey best = null;
            float bestSqr = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                Prey prey = hits[i].GetComponentInParent<Prey>();
                if (prey == null) continue;
                Vector3 offset = prey.transform.position - here;
                if (!hunt.InGrab(forward, offset)) continue;
                float sqr = offset.sqrMagnitude;
                if (sqr >= bestSqr) continue;
                best = prey;
                bestSqr = sqr;
            }
            if (best == null) return;

            RunState run = RunState.Instance;
            if (run != null) run.RaiseFeedback(ThreatBeat.PreyCatch);
            AnyPreyCaught?.Invoke(transform, best.transform.position);
            best.GetCaught();
            if (run == null || run.IsDead || !hunt.GrabIsAmbush) return;
            run.RaiseFeedback(ThreatBeat.ReedAmbush);
        }

        private void PoseForelegs(bool grabbing)
        {
            Quaternion swing = Quaternion.Euler(grabbing ? -grabSwingDegrees : 0f, 0f, 0f);
            if (foreLeft != null) foreLeft.localRotation = foreLeftRest * swing;
            if (foreRight != null) foreRight.localRotation = foreRightRest * swing;
        }

        /// <summary>The ground's height under <paramref name="point"/>: the first solid surface below, skipping this nymph.</summary>
        private float GroundUnder(Vector3 point) => GroundAt(point, transform, null, point.y, groundHits);

        /// <summary>
        /// The reed ground's height under <paramref name="point"/>, probed the way the nymph probes its own: the highest
        /// solid (non-trigger) surface from 2 m above to 4 m below, skipping <paramref name="self"/> and
        /// <paramref name="alsoSkip"/> (either may be null). <paramref name="fallback"/> where nothing is there. Its prey
        /// uses it too, so a springtail always walks on the same ground as the nymph.
        /// </summary>
        public static float GroundAt(Vector3 point, Transform self, Transform alsoSkip, float fallback, RaycastHit[] buffer)
        {
            var origin = new Vector3(point.x, point.y + GroundProbeLift, point.z);
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, buffer, GroundProbeDepth, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                Transform hit = buffer[i].transform;
                if (self != null && hit.IsChildOf(self)) continue;
                if (alsoSkip != null && hit.IsChildOf(alsoSkip)) continue;
                if (buffer[i].point.y > best) best = buffer[i].point.y;
            }
            return float.IsNegativeInfinity(best) ? fallback : best;
        }
    }
}
