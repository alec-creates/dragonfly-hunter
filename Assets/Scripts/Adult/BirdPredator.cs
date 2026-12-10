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

        private DragonflyController prey;
        private Vector3 centre;
        private Vector3 velocity;
        private State state = State.Circle;
        private float angle;
        private float timer;

        public bool IsDiving => state == State.Dive;

        private void Start()
        {
            prey = FindFirstObjectByType<DragonflyController>();
            centre = new Vector3(transform.position.x, 0f, transform.position.z);
            angle = Random.Range(0f, Mathf.PI * 2f);
            timer = restSeconds;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            switch (state)
            {
                case State.Circle: Circle(dt); break;
                case State.Dive: Dive(dt); break;
                case State.Recover: Recover(dt); break;
            }

            if (velocity.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(velocity);
        }

        private Vector3 CirclePoint() =>
            centre + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * circleRadius + Vector3.up * circleHeight;

        private void Circle(float dt)
        {
            angle += circleSpeed / circleRadius * dt;
            MoveTowards(CirclePoint(), circleSpeed * 1.5f, dt);

            timer -= dt;
            if (timer <= 0f && CanSeePrey())
            {
                state = State.Dive;
                timer = maxDiveSeconds;
                velocity = (prey.transform.position - transform.position).normalized * diveSpeed;
            }
        }

        private void Dive(float dt)
        {
            if (prey == null || PreyOffLimits())
            {
                state = State.Recover;
                return;
            }

            Vector3 aim = InterceptAssist.PredictIntercept(transform.position, diveSpeed, prey.transform.position, prey.Velocity);
            Vector3 desired = (aim - transform.position).normalized * diveSpeed;
            velocity = Vector3.RotateTowards(velocity, desired, diveTurnDegreesPerSecond * Mathf.Deg2Rad * dt, 0f);
            transform.position += velocity * dt;

            Vector3 toPrey = prey.transform.position - transform.position;
            if (toPrey.magnitude <= catchRadius && RunState.Instance != null)
            {
                RunState.Instance.Kill("Caught by a bird");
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

        private bool CanSeePrey()
        {
            if (prey == null || PreyOffLimits()) return false;
            Vector3 to = prey.transform.position - transform.position;
            return to.magnitude <= detectRange * Traits.Get(Stat.BirdDetect) && prey.transform.position.y < transform.position.y - 1f;
        }

        private static bool PreyOffLimits()
        {
            if (RunState.Instance != null && RunState.Instance.IsDead) return true;
            return GameSession.Exists && (GameSession.Instance.GenerationComplete || GameSession.Instance.IsTransitioning);
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, detectRange);
        }
    }
}
