using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Nymph
{
    /// <summary>
    /// Quick prey that cruises in lazy curves, then darts away in a fast burst when the nymph
    /// gets close. Bursts have a cooldown, so a patient ambush can still land a strike.
    /// Needs <see cref="Prey"/> with Use Custom Movement ticked.
    /// </summary>
    [RequireComponent(typeof(Prey))]
    public class BurstSwimmerMotion : MonoBehaviour
    {
        [SerializeField] private float cruiseSpeed = 2.2f;
        [SerializeField] private float cruiseTurnDegrees = 70f;
        [SerializeField] private float burstSpeed = 9f;
        [SerializeField] private float burstDuration = 0.35f;
        [SerializeField] private float burstCooldown = 1.6f;
        [SerializeField] private float burstAngleJitter = 35f;
        [SerializeField] private float panicRadius = 4.5f;
        [SerializeField] private float arenaHalfSize = 13f;

        private Rigidbody body;
        private NymphController threat;
        private Prey prey;
        private Vector3 heading;
        private float turnSign = 1f;
        private float turnTimer;
        private float burstTimeLeft;
        private float cooldownLeft;

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            RigAnimator.Ensure<SwimWag>(gameObject, transform);
            Vector2 r = Random.insideUnitCircle.normalized;
            heading = new Vector3(r.x, 0f, r.y);
        }

        private void Start()
        {
            threat = NymphController.FindInScene();
            prey = GetComponent<Prey>();
        }

        private void FixedUpdate()
        {
            if (GameSession.GameplayPaused)
            {
                body.linearVelocity = Vector3.zero;
                return;
            }

            float dt = Time.fixedDeltaTime;
            cooldownLeft = Mathf.Max(0f, cooldownLeft - dt);
            Vector3 p = transform.position;

            if (burstTimeLeft <= 0f && cooldownLeft <= 0f && NymphController.IsInPlay(threat))
            {
                Vector3 away = p - threat.transform.position;
                away.y = 0f;
                if (away.sqrMagnitude < panicRadius * panicRadius && away.sqrMagnitude > 0.0001f)
                {
                    heading = Quaternion.Euler(0f, Random.Range(-burstAngleJitter, burstAngleJitter), 0f) * away.normalized;
                    burstTimeLeft = burstDuration;
                    cooldownLeft = burstCooldown;
                }
            }

            float speed;
            if (burstTimeLeft > 0f)
            {
                burstTimeLeft -= dt;
                speed = burstSpeed;
            }
            else
            {
                turnTimer -= dt;
                if (turnTimer <= 0f)
                {
                    turnSign = Random.value < 0.5f ? -1f : 1f;
                    turnTimer = Random.Range(0.8f, 2f);
                }
                heading = Quaternion.Euler(0f, turnSign * cruiseTurnDegrees * dt, 0f) * heading;
                speed = cruiseSpeed;
            }

            Vector3 fromCentre = p - (prey != null ? prey.ArenaCentre : Vector3.zero);
            if (Mathf.Abs(fromCentre.x) > arenaHalfSize || Mathf.Abs(fromCentre.z) > arenaHalfSize)
                heading = new Vector3(-fromCentre.x, 0f, -fromCentre.z).normalized;

            body.linearVelocity = heading * speed;
            body.MoveRotation(Quaternion.LookRotation(heading, Vector3.up));
        }
    }
}
