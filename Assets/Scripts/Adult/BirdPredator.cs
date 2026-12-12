using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// A bird that circles high above the marsh and dives at the dragonfly when it flies below.
    /// The dive aims at where the dragonfly is going, but the bird can only turn so fast,
    /// so a well-timed dart to the side makes it miss. After a dive it climbs back and rests.
    /// The circle is centred on wherever the bird is placed in the scene.
    /// </summary>
    public class BirdPredator : MonoBehaviour
    {
        private enum State { Circle, Dive, Recover }

        [Header("Circling")]
        [SerializeField] private float circleRadius = 14f;
        [SerializeField] private float circleHeight = 18f;
        [SerializeField] private float circleSpeed = 9f;

        [Header("Diving")]
        [SerializeField] private float detectRange = 24f;
        [SerializeField] private float diveSpeed = 19f;
        [Tooltip("How sharply the bird can correct its dive. Lower = easier to dodge.")]
        [SerializeField] private float diveTurnDegreesPerSecond = 70f;
        [SerializeField] private float maxDiveSeconds = 3f;
        [SerializeField] private float catchRadius = 1.1f;

        [Header("Recovery")]
        [SerializeField] private float recoverSpeed = 8f;
        [SerializeField] private float restSeconds = 3f;

        [Header("Threat")]
        [Tooltip("Threat while the bird can see the dragonfly but has not dived.")]
        [SerializeField] private float lockThreat = 0.34f;
        [Tooltip("Threat at the start of a dive. It ramps from here to 1 at catch range.")]
        [SerializeField] private float diveThreatFloor = 0.72f;
        [Tooltip("Threat filled by hunting past the egg quota, even before the bird has sight. Reaches this at four extra flies.")]
        [SerializeField] private float clutchThreatAtFourFlies = 0.3f;

        [Header("Clutch pressure")]
        [Tooltip("How much each fly past the egg quota shortens the rest between dives, as a fraction of restSeconds.")]
        [SerializeField] private float restReductionPerExtraFly = 0.12f;
        [SerializeField] private float maxRestReduction = 0.6f;
        [Tooltip("Extra detection range per fly past the quota, as a fraction of detectRange.")]
        [SerializeField] private float detectBonusPerExtraFly = 0.08f;
        [SerializeField] private float maxDetectBonus = 0.5f;
        [Tooltip("Extra dive speed per fly past the quota, as a fraction of diveSpeed.")]
        [SerializeField] private float diveSpeedBonusPerExtraFly = 0.05f;
        [SerializeField] private float maxDiveSpeedBonus = 0.25f;

        private DragonflyController prey;
        private GoalPond goal;
        private DragonflyCatcher clutchCatcher;
        private Vector3 centre;
        private Vector3 velocity;
        private State state = State.Circle;
        private float angle;
        private float timer;
        private float threat;
        private bool hadSight;

        public bool IsDiving => state == State.Dive;
        /// <summary>0 while circling unseen, a lock level once the bird has sight, up to 1 at the bottom of a dive.</summary>
        public float Threat => threat;

        private void Start()
        {
            prey = FindFirstObjectByType<DragonflyController>();
            goal = FindFirstObjectByType<GoalPond>();
            if (prey != null) clutchCatcher = prey.GetComponent<DragonflyCatcher>();
            centre = new Vector3(transform.position.x, 0f, transform.position.z);
            angle = Random.Range(0f, Mathf.PI * 2f);
            timer = restSeconds;
        }

        private void Update()
        {
            if (GameSession.GameplayPaused)
            {
                velocity = Vector3.zero;
                threat = 0f;
                hadSight = false;
                return;
            }

            float dt = Time.deltaTime;
            switch (state)
            {
                case State.Circle: Circle(dt); break;
                case State.Dive: Dive(dt); break;
                case State.Recover: Recover(dt); break;
            }

            if (velocity.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(velocity);
            PublishThreat();
        }

        private Vector3 CirclePoint() =>
            centre + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * circleRadius + Vector3.up * circleHeight;

        private void Circle(float dt)
        {
            angle += circleSpeed / circleRadius * dt;
            MoveTowards(CirclePoint(), circleSpeed * 1.5f, dt);

            // Extra flies past the egg quota shorten this rest immediately, not only on the next cycle.
            // A husk stun pauses the countdown so the bird cannot dive the instant the stun ends.
            if (!PredatorsStunned) timer -= dt * RestUrgency;
            if (timer <= 0f && CanSeePrey())
            {
                state = State.Dive;
                timer = maxDiveSeconds;
                velocity = (prey.transform.position - transform.position).normalized * ScaledDiveSpeed;
                // PublishThreat sees Dive and will not also emit a lock on this frame.
                if (RunState.Instance != null) RunState.Instance.RaiseFeedback(ThreatBeat.PredatorDive);
            }
        }

        private void Dive(float dt)
        {
            if (prey == null || PreyOffLimits() || PredatorsStunned)
            {
                state = State.Recover;
                return;
            }

            float speed = ScaledDiveSpeed;
            Vector3 aim = InterceptAssist.PredictIntercept(transform.position, speed, prey.transform.position, prey.Velocity);
            Vector3 desired = (aim - transform.position).normalized * speed;
            velocity = Vector3.RotateTowards(velocity, desired, diveTurnDegreesPerSecond * Mathf.Deg2Rad * dt, 0f);
            transform.position += velocity * dt;

            Vector3 toPrey = prey.transform.position - transform.position;
            if (toPrey.magnitude <= catchRadius && RunState.Instance != null)
            {
                RunState.Instance.KillFromThreat("Caught by a bird", transform.position, prey.transform.position);
                state = State.Recover;
                return;
            }

            // Give up when the dive runs long, nears the water, or has clearly overshot.
            timer -= dt;
            bool overshot = Vector3.Dot(velocity, toPrey) < 0f && toPrey.magnitude > 3f;
            if (timer <= 0f || transform.position.y < 0.8f || overshot) state = State.Recover;
        }

        private void Recover(float dt)
        {
            angle += circleSpeed / circleRadius * dt;
            Vector3 target = CirclePoint();
            MoveTowards(target, recoverSpeed, dt);
            if ((target - transform.position).sqrMagnitude < 1f)
            {
                state = State.Circle;
                timer = restSeconds;
            }
        }

        private void MoveTowards(Vector3 target, float speed, float dt)
        {
            Vector3 next = Vector3.MoveTowards(transform.position, target, speed * dt);
            velocity = dt > 0f ? (next - transform.position) / dt : Vector3.zero;
            transform.position = next;
        }

        private void PublishThreat()
        {
            float clutch = ClutchThreat;

            if (state == State.Dive && prey != null && !PreyOffLimits())
            {
                hadSight = false;
                float range = detectRange * DetectScale * Traits.Get(Stat.BirdDetect);
                float span = range - catchRadius;
                float dist = (prey.transform.position - transform.position).magnitude;
                float closeness = span > 0.01f ? 1f - Mathf.Clamp01((dist - catchRadius) / span) : 1f;
                threat = Mathf.Clamp01(Mathf.Max(Mathf.Lerp(diveThreatFloor, 1f, closeness), clutch));
                return;
            }

            if (state == State.Circle && CanSeePrey())
            {
                threat = Mathf.Clamp01(Mathf.Max(lockThreat, clutch));
                if (!hadSight)
                {
                    hadSight = true;
                    if (RunState.Instance != null) RunState.Instance.RaiseFeedback(ThreatBeat.PredatorLock);
                }
                return;
            }

            hadSight = false;
            // Past the egg quota the marsh stays uneasy even while the bird is still circling out of sight.
            threat = clutch;
        }

        private float ClutchThreat => Mathf.Clamp01(ExtraFlies / 4f) * clutchThreatAtFourFlies;

        private bool CanSeePrey()
        {
            if (prey == null || PreyOffLimits()) return false;
            Vector3 to = prey.transform.position - transform.position;
            if (PredatorsStunned) return false;
            return to.magnitude <= detectRange * DetectScale * Traits.Get(Stat.BirdDetect)
                && prey.transform.position.y < transform.position.y - 1f;
        }

        private static bool PreyOffLimits() => GameSession.GameplayPaused;

        private static bool PredatorsStunned => RunState.Instance != null && RunState.Instance.PredatorsStunned;

        private int ExtraFlies
        {
            get
            {
                if (goal == null || clutchCatcher == null) return 0;
                return ClutchBonus.ExtraFlies(clutchCatcher.CatchCount, goal.FliesNeeded);
            }
        }

        private float RestUrgency
        {
            get
            {
                float reduction = Mathf.Min(maxRestReduction, ExtraFlies * restReductionPerExtraFly);
                return 1f / Mathf.Max(0.25f, 1f - reduction);
            }
        }

        private float DetectScale => 1f + Mathf.Min(maxDetectBonus, ExtraFlies * detectBonusPerExtraFly);

        private float ScaledDiveSpeed => diveSpeed * (1f + Mathf.Min(maxDiveSpeedBonus, ExtraFlies * diveSpeedBonusPerExtraFly));

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, detectRange);
        }
    }
}
