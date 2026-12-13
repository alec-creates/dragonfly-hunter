using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Fast, twitchy flight: heads for random points in the fly's area while snapping side to side,
    /// and turns tail when the dragonfly closes in. Writes its velocity to <see cref="FlyPrey"/>
    /// so the lead marker can still predict it. Needs FlyPrey with Use Custom Movement ticked.
    /// </summary>
    [RequireComponent(typeof(FlyPrey))]
    public class ZigZagFlightMotion : MonoBehaviour
    {
        [SerializeField] private float speed = 8f;
        [SerializeField] private float zigSpeed = 5f;
        [SerializeField] private float minZigTime = 0.25f;
        [SerializeField] private float maxZigTime = 0.5f;
        [SerializeField] private float minLegTime = 0.8f;
        [SerializeField] private float maxLegTime = 1.6f;
        [SerializeField] private float turnRate = 5f;
        [SerializeField] private float panicRadius = 6f;

        private FlyPrey fly;
        private Transform hunter;
        private Vector3 heading;
        private Vector3 forward;
        private float zigSign = 1f;
        private float zigTimer;
        private float legTimer;

        private void Awake()
        {
            fly = GetComponent<FlyPrey>();
            heading = Random.onUnitSphere;
            heading.y *= 0.3f;
            heading.Normalize();
            forward = heading;
        }

        private void Start()
        {
            DragonflyController dragonfly = FindAnyObjectByType<DragonflyController>();
            if (dragonfly != null) hunter = dragonfly.transform;
            PickNewLeg();
        }

        private void Update()
        {
            // On a client the host moves this fly; FlyPrey tracks its velocity from that motion.
            if (fly.IsRemoteCopy) return;

            if (GameSession.GameplayPaused && !NetSession.IsActive)
            {
                fly.SetExternalVelocity(Vector3.zero);
                return;
            }

            float dt = Time.deltaTime;
            Vector3 p = transform.position;

            legTimer -= dt;
            if (hunter != null && (hunter.position - p).sqrMagnitude < panicRadius * panicRadius)
            {
                Vector3 away = p - hunter.position;
                away.y *= 0.4f;
                if (away.sqrMagnitude > 0.01f) heading = away.normalized;
                legTimer = minLegTime;
            }
            else if (legTimer <= 0f || !InsideArea(p))
            {
                PickNewLeg();
            }

            zigTimer -= dt;
            if (zigTimer <= 0f)
            {
                zigSign = -zigSign;
                zigTimer = Random.Range(minZigTime, maxZigTime);
            }

            forward = Vector3.Slerp(forward, heading, turnRate * dt).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, forward);
            if (side.sqrMagnitude < 0.01f) side = Vector3.right;
            side.Normalize();

            Vector3 velocity = forward * speed + side * (zigSign * zigSpeed);
            fly.SetExternalVelocity(velocity);
            transform.position = p + velocity * dt;
            transform.rotation = Quaternion.LookRotation(velocity);
        }

        private void PickNewLeg()
        {
            Vector3 centre = fly.AreaCentre;
            Vector3 point = centre + Vector3.Scale(new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f)), fly.AreaHalfSize);
            Vector3 toPoint = point - transform.position;
            if (toPoint.sqrMagnitude > 0.01f) heading = toPoint.normalized;
            legTimer = Random.Range(minLegTime, maxLegTime);
        }

        private bool InsideArea(Vector3 p)
        {
            Vector3 d = p - fly.AreaCentre;
            Vector3 h = fly.AreaHalfSize;
            return Mathf.Abs(d.x) <= h.x && Mathf.Abs(d.y) <= h.y && Mathf.Abs(d.z) <= h.z;
        }
    }
}
