using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Nymph
{
    /// <summary>
    /// Slow, armoured prey that crawls between spots inside reed cover. When the nymph comes close
    /// it trundles off to the reed bed farthest from the nymph instead of sprinting in the open.
    /// Needs <see cref="Prey"/> with Use Custom Movement ticked.
    /// </summary>
    [RequireComponent(typeof(Prey))]
    public class ReedHuggerMotion : MonoBehaviour
    {
        [SerializeField] private float crawlSpeed = 0.9f;
        [SerializeField] private float fleeSpeed = 2f;
        [SerializeField] private float fleeRadius = 3.5f;
        [SerializeField] private float turnSpeedDegrees = 120f;
        [SerializeField] private float arriveDistance = 0.4f;
        [Tooltip("Used only when the scene has no HidingCover.")]
        [SerializeField] private float arenaHalfSize = 13f;

        private Rigidbody body;
        private NymphController threat;
        private Prey prey;
        private HidingCover[] covers;
        private HidingCover currentCover;
        private Vector3 target;
        private bool fleeing;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            RigAnimator.Ensure<CrawlWave>(gameObject, transform);
        }

        private void Start()
        {
            threat = NymphController.FindInScene();
            prey = GetComponent<Prey>();
            covers = FindObjectsByType<HidingCover>();
            currentCover = NearestCover(transform.position);
            PickTarget();
        }

        private void FixedUpdate()
        {
            if (GameSession.GameplayPaused)
            {
                body.linearVelocity = Vector3.zero;
                return;
            }

            Vector3 p = transform.position;
            bool threatened = NymphController.IsInPlay(threat) && FlatSqrDistance(threat.transform.position, p) < fleeRadius * fleeRadius;
            if (threatened && !fleeing)
            {
                fleeing = true;
                currentCover = FarthestCoverFrom(threat.transform.position);
                PickTarget();
            }

            Vector3 toTarget = target - p;
            toTarget.y = 0f;
            if (toTarget.sqrMagnitude < arriveDistance * arriveDistance)
            {
                fleeing = false;
                PickTarget();
                toTarget = target - p;
                toTarget.y = 0f;
            }

            Vector3 direction = toTarget.normalized;
            body.linearVelocity = direction * (fleeing ? fleeSpeed : crawlSpeed);

            if (direction.sqrMagnitude > 0.01f)
            {
                Quaternion facing = Quaternion.LookRotation(direction, Vector3.up);
                body.MoveRotation(Quaternion.RotateTowards(body.rotation, facing, turnSpeedDegrees * Time.fixedDeltaTime));
            }
        }

        private void PickTarget()
        {
            Vector3 p = transform.position;
            if (currentCover != null)
            {
                Bounds b = currentCover.GetComponent<Collider>().bounds;
                // Stay off the edge of the bed so the larva reads as tucked into the reeds.
                target = new Vector3(
                    b.center.x + Random.Range(-b.extents.x, b.extents.x) * 0.8f,
                    p.y,
                    b.center.z + Random.Range(-b.extents.z, b.extents.z) * 0.8f);
            }
            else
            {
                Vector3 centre = prey != null ? prey.ArenaCentre : Vector3.zero;
                target = new Vector3(centre.x + Random.Range(-arenaHalfSize, arenaHalfSize), p.y, centre.z + Random.Range(-arenaHalfSize, arenaHalfSize));
            }
        }

        private HidingCover NearestCover(Vector3 from)
        {
            HidingCover best = null;
            float bestSqr = float.MaxValue;
            for (int i = 0; i < covers.Length; i++)
            {
                float d = FlatSqrDistance(covers[i].transform.position, from);
                if (d < bestSqr) { bestSqr = d; best = covers[i]; }
            }
            return best;
        }

        private HidingCover FarthestCoverFrom(Vector3 from)
        {
            HidingCover best = currentCover;
            float bestSqr = -1f;
            for (int i = 0; i < covers.Length; i++)
            {
                float d = FlatSqrDistance(covers[i].transform.position, from);
                if (d > bestSqr) { bestSqr = d; best = covers[i]; }
            }
            return best;
        }

        private static float FlatSqrDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return dx * dx + dz * dz;
        }
    }
}
