using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// A few water striders skating on one pond: each glides, slows, pauses, then kicks off again in a new direction,
    /// leaving a small ripple ring. Purely for life; nothing hunts them.
    /// </summary>
    public class WaterStriders : MonoBehaviour
    {
        [SerializeField] private Transform[] striders = new Transform[0];
        [SerializeField] private ParticleSystem ripples;
        [Tooltip("Striders keep within this distance of the pond centre (this transform).")]
        [SerializeField] private float radius = 5f;
        [SerializeField] private float surfaceHeight = 0.07f;
        [SerializeField] private Vector2 kickSpeed = new Vector2(1.2f, 2.6f);
        [SerializeField] private Vector2 pauseSeconds = new Vector2(0.4f, 2.2f);
        [Tooltip("How quickly a glide slows down.")]
        [SerializeField] private float drag = 2.2f;

        private Vector3[] velocities;
        private float[] pauses;

        public void Configure(Transform[] bugs, ParticleSystem rippleSystem, float pondRadius, float height)
        {
            striders = bugs;
            ripples = rippleSystem;
            radius = pondRadius;
            surfaceHeight = height;
        }

        private void Awake()
        {
            velocities = new Vector3[striders.Length];
            pauses = new float[striders.Length];
            for (int i = 0; i < pauses.Length; i++) pauses[i] = Random.Range(0f, pauseSeconds.y);
        }

        private void Update()
        {
            if (GameSession.GameplayPaused) return;
            float dt = Time.deltaTime;
            Vector3 centre = transform.position;
            float damping = Mathf.Exp(-drag * dt);

            for (int i = 0; i < striders.Length; i++)
            {
                Transform bug = striders[i];
                if (bug == null) continue;

                if (pauses[i] > 0f)
                {
                    pauses[i] -= dt;
                    if (pauses[i] <= 0f) Kick(i, bug.position, centre);
                    continue;
                }

                Vector3 p = bug.position + velocities[i] * dt;
                velocities[i] *= damping;
                Vector3 flat = new Vector3(p.x - centre.x, 0f, p.z - centre.z);
                if (flat.sqrMagnitude > radius * radius)
                {
                    // Bump off the shore back toward open water.
                    flat = flat.normalized * radius;
                    velocities[i] = Vector3.Reflect(velocities[i], flat.normalized) * 0.5f;
                }
                bug.position = new Vector3(centre.x + flat.x, surfaceHeight, centre.z + flat.z);
                if (velocities[i].sqrMagnitude > 0.01f) bug.rotation = Quaternion.LookRotation(velocities[i]);
                if (velocities[i].sqrMagnitude < 0.04f) pauses[i] = Random.Range(pauseSeconds.x, pauseSeconds.y);
            }
        }

        private void Kick(int i, Vector3 from, Vector3 centre)
        {
            Vector2 dir = Random.insideUnitCircle.normalized;
            // Lean away from the shore so striders do not pile up at the edge.
            Vector3 home = centre - from;
            home.y = 0f;
            Vector3 heading = new Vector3(dir.x, 0f, dir.y) + home / Mathf.Max(1f, radius) * 0.8f;
            if (heading.sqrMagnitude < 0.0001f) heading = Vector3.forward;
            velocities[i] = heading.normalized * Random.Range(kickSpeed.x, kickSpeed.y);

            if (ripples == null) return;
            var emit = new ParticleSystem.EmitParams { position = new Vector3(from.x, surfaceHeight + 0.01f, from.z), applyShapeToPosition = false };
            ripples.Emit(emit, 1);
        }
    }
}
