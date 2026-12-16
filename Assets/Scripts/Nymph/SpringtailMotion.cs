using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Nymph
{
    /// <summary>
    /// A springtail, the mantis nymph's small prey: it potters about on the ground of the reeds and, once it notices the
    /// nymph, springs away in short hops. It notices the nymph at <see cref="MantisNymphController.PreyNoticeRange"/>, so a nymph
    /// frozen in the reeds lets it wander into reach. It springs off a moment after noticing, so a grab already in reach
    /// lands. Custom movement for its <see cref="Prey"/>, which pays the catch.
    /// Keeps to the reeds it was spawned for (plus a margin) and follows the ground.
    /// </summary>
    [RequireComponent(typeof(Prey))]
    public class SpringtailMotion : MonoBehaviour
    {
        [SerializeField] private float wanderSpeed = 0.5f;
        [SerializeField] private float hopSpeed = 4.5f;
        [SerializeField] private float hopSeconds = 0.22f;
        [SerializeField] private float hopRestSeconds = 0.35f;
        [SerializeField] private float wanderTurnSeconds = 1.8f;
        [Tooltip("Seconds between noticing the nymph and springing away. Longer than the nymph's wind-up, so a grab already in reach lands.")]
        [SerializeField] private float startleSeconds = 0.2f;
        [Tooltip("Height above the ground it walks at.")]
        [SerializeField] private float groundHeight = 0.05f;
        [Tooltip("How high a hop arcs, in metres.")]
        [SerializeField] private float hopHeight = 0.25f;

        private readonly RaycastHit[] groundHits = new RaycastHit[8];

        private Rigidbody body;
        private MantisNymphController nymph;
        private HabitatZone reeds;
        private float margin;
        private Vector3 heading;
        private float turnLeft;
        private float hopLeft;
        private float restLeft;
        private float noticedFor;

        /// <summary>The area to keep to, and the nymph to keep away from. Called by the spawner right after it makes this.</summary>
        public void Configure(HabitatZone zone, float extraMetres, MantisNymphController hunter)
        {
            reeds = zone;
            margin = extraMetres;
            nymph = hunter;
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            PickHeading();
        }

        private void FixedUpdate()
        {
            if (GameSession.GameplayPaused) return;
            float dt = Time.fixedDeltaTime;
            Vector3 p = body.position;

            Vector3 away = Vector3.zero;
            if (MantisNymphController.IsInPlay(nymph))
            {
                away = p - nymph.transform.position;
                away.y = 0f;
                float notice = nymph.PreyNoticeRange;
                if (away.sqrMagnitude > notice * notice) away = Vector3.zero;
            }

            noticedFor = away.sqrMagnitude > 0f ? noticedFor + dt : 0f;
            restLeft = Mathf.Max(0f, restLeft - dt);
            if (hopLeft <= 0f && restLeft <= 0f && noticedFor >= startleSeconds)
            {
                // Spring off away from the nymph, a little to one side so a chase is not a straight line.
                heading = Quaternion.Euler(0f, Random.Range(-35f, 35f), 0f) * away.normalized;
                hopLeft = hopSeconds;
            }

            float speed;
            float lift = 0f;
            if (hopLeft > 0f)
            {
                hopLeft -= dt;
                speed = hopSpeed;
                float t = 1f - Mathf.Clamp01(hopLeft / hopSeconds);
                lift = Mathf.Sin(t * Mathf.PI) * hopHeight;
                if (hopLeft <= 0f) restLeft = hopRestSeconds;
            }
            else
            {
                turnLeft -= dt;
                if (turnLeft <= 0f) PickHeading();
                speed = wanderSpeed;
            }

            // Read the reeds each step: a new marsh seed moves them.
            Vector3 centre = reeds != null ? reeds.transform.position : p;
            Vector3 halfSize = reeds != null ? reeds.Size * 0.5f + new Vector3(margin, 0f, margin) : Vector3.one;
            Vector3 offset = p - centre;
            if (Mathf.Abs(offset.x) > halfSize.x || Mathf.Abs(offset.z) > halfSize.z)
            {
                heading = new Vector3(-offset.x, 0f, -offset.z).normalized;
                // Far outside (the marsh was rebuilt elsewhere): start again inside.
                if (Mathf.Abs(offset.x) > halfSize.x * 2f || Mathf.Abs(offset.z) > halfSize.z * 2f)
                    p = centre + new Vector3(Random.Range(-halfSize.x, halfSize.x), 0f, Random.Range(-halfSize.z, halfSize.z));
            }

            p += heading * (speed * dt);
            p.y = GroundUnder(p) + groundHeight + lift;
            body.position = p;
            body.linearVelocity = Vector3.zero;
            if (heading.sqrMagnitude > 0.01f) body.rotation = Quaternion.LookRotation(heading, Vector3.up);
        }

        private void PickHeading()
        {
            Vector2 r = Random.insideUnitCircle.normalized;
            heading = new Vector3(r.x, 0f, r.y);
            turnLeft = wanderTurnSeconds * Random.Range(0.6f, 1.4f);
        }

        private float GroundUnder(Vector3 point)
        {
            var origin = new Vector3(point.x, point.y + 2f, point.z);
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                if (groundHits[i].rigidbody == body) continue;
                if (groundHits[i].point.y > best) best = groundHits[i].point.y;
            }
            return float.IsNegativeInfinity(best) ? point.y - groundHeight : best;
        }
    }
}
