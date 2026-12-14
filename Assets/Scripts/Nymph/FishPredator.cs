using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Nymph
{
    /// <summary>
    /// A fish that patrols the pond and hunts the nymph.
    /// Patrol: swims between waypoints. Chase: spots the nymph inside its view cone and follows it.
    /// The fish turns slower than the nymph, so a well-timed dash or hiding in reeds escapes it.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    public class FishPredator : MonoBehaviour
    {
        private enum State { Patrol, Chase }

        [SerializeField] private Transform[] patrolPoints;
        [SerializeField] private float patrolSpeed = 2.5f;
        [SerializeField] private float chaseSpeed = 4.6f;
        [SerializeField] private float turnSpeedDegrees = 150f;

        [Header("Senses")]
        [SerializeField] private float sightRange = 6f;
        [SerializeField] private float sightAngle = 110f;
        [Tooltip("Seconds the fish keeps chasing after losing sight of the nymph.")]
        [SerializeField] private float giveUpTime = 1.5f;
        [SerializeField] private float biteRange = 0.9f;
        [Tooltip("Distance from the fish's centre to its mouth.")]
        [SerializeField] private float mouthOffset = 1.0f;

        [Header("Threat")]
        [Tooltip("How threatening a chase already feels at the edge of sight. Bite range is 1.")]
        [SerializeField] private float chaseThreatFloor = 0.28f;

        private Rigidbody body;
        private NymphController nymph;
        private State state = State.Patrol;
        private int patrolIndex;
        private float lostSightTimer;
        private float threat;

        /// <summary>0 when the nymph is unseen or hidden, up to 1 as a chase reaches bite range.</summary>
        public float Threat => threat;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            body.useGravity = false;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.constraints = RigidbodyConstraints.FreezePositionY | RigidbodyConstraints.FreezeRotation;
        }

        private void Start()
        {
            nymph = NymphController.FindInScene();
        }

        private void FixedUpdate()
        {
            // Menus, fades, and a husk stun: stop and do not bite. A stun drops the chase so it has to spot the nymph again.
            bool hold = GameSession.GameplayPaused || (RunState.Instance != null && RunState.Instance.PredatorsStunned);
            if (hold)
            {
                state = State.Patrol;
                threat = 0f;
                body.linearVelocity = Vector3.zero;
                return;
            }

            // An adult has left the pond: the fish forgets it and patrols.
            NymphController prey = NymphController.IsInPlay(nymph) ? nymph : null;
            Vector3 toNymph = prey != null ? Flat(prey.transform.position - transform.position) : Vector3.zero;
            UpdateState(toNymph);

            Vector3 target;
            float speed;
            if (state == State.Chase && prey != null)
            {
                target = prey.transform.position;
                speed = chaseSpeed;

                Vector3 mouth = transform.position + transform.forward * mouthOffset;
                bool inBiteRange = Flat(prey.transform.position - mouth).magnitude <= biteRange;
                if (!prey.IsHidden && inBiteRange && RunState.Instance != null)
                    RunState.Instance.KillFromThreat("Eaten by a fish", mouth, prey.transform.position);
            }
            else
            {
                target = CurrentPatrolPoint();
                speed = patrolSpeed;
                if (Flat(target - transform.position).magnitude < 0.75f) AdvancePatrol();
            }

            SteerToward(target, speed);
        }

        private void UpdateState(Vector3 toNymph)
        {
            if (!NymphController.IsInPlay(nymph))
            {
                state = State.Patrol;
                threat = 0f;
                return;
            }

            float range = sightRange * Traits.Get(Stat.FishSight);
            bool inRange = toNymph.magnitude <= range;
            bool visible = inRange && !nymph.IsHidden;
            bool beganChase = false;

            if (state == State.Patrol)
            {
                bool inCone = Vector3.Angle(transform.forward, toNymph) <= sightAngle * 0.5f;
                if (visible && inCone)
                {
                    state = State.Chase;
                    lostSightTimer = giveUpTime;
                    beganChase = true;
                }
            }
            else
            {
                lostSightTimer = visible ? giveUpTime : lostSightTimer - Time.fixedDeltaTime;
                if (lostSightTimer <= 0f) state = State.Patrol;
            }

            // Relief follows sight, not the give-up timer. Hiding or leaving range drops the
            // signal immediately; the presenter eases the vignette out while the fish is still turning away.
            if (state == State.Chase && visible)
            {
                float closeness = 1f - Mathf.Clamp01(Mathf.InverseLerp(biteRange, range, toNymph.magnitude));
                threat = Mathf.Clamp01(Mathf.Lerp(chaseThreatFloor, 1f, closeness));
            }
            else
            {
                threat = 0f;
            }

            if (beganChase && RunState.Instance != null)
                RunState.Instance.RaiseFeedback(ThreatBeat.PredatorLock);
        }

        private void SteerToward(Vector3 target, float speed)
        {
            Vector3 direction = Flat(target - transform.position);
            if (direction.sqrMagnitude > 0.01f)
            {
                Quaternion facing = Quaternion.LookRotation(direction.normalized, Vector3.up);
                body.MoveRotation(Quaternion.RotateTowards(body.rotation, facing, turnSpeedDegrees * Time.fixedDeltaTime));
            }
            // Always swim forward: the fish has a turning circle, which is what makes it dodgeable.
            body.linearVelocity = transform.forward * speed;
        }

        private Vector3 CurrentPatrolPoint()
        {
            if (patrolPoints == null || patrolPoints.Length == 0) return Vector3.zero;
            return patrolPoints[patrolIndex].position;
        }

        private void AdvancePatrol()
        {
            if (patrolPoints == null || patrolPoints.Length == 0) return;
            patrolIndex = (patrolIndex + 1) % patrolPoints.Length;
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = state == State.Chase ? Color.red : Color.yellow;
            Gizmos.DrawWireSphere(transform.position, sightRange);
            Vector3 left = Quaternion.Euler(0f, -sightAngle * 0.5f, 0f) * transform.forward;
            Vector3 right = Quaternion.Euler(0f, sightAngle * 0.5f, 0f) * transform.forward;
            Gizmos.DrawLine(transform.position, transform.position + left * sightRange);
            Gizmos.DrawLine(transform.position, transform.position + right * sightRange);
        }
    }
}
