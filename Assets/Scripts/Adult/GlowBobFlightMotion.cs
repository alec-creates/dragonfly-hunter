using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Gentle, readable flight: drifts in wide loops around a slowly wandering centre, bobbing up
    /// and down, while its glow light pulses. Writes its velocity to <see cref="FlyPrey"/> so the
    /// lead marker can predict it. Needs FlyPrey with Use Custom Movement ticked.
    /// </summary>
    [RequireComponent(typeof(FlyPrey))]
    public class GlowBobFlightMotion : MonoBehaviour
    {
        [SerializeField] private float loopRadius = 3f;
        [SerializeField] private float loopSpeedDegrees = 50f;
        [SerializeField] private float bobHeight = 0.8f;
        [SerializeField] private float bobFrequency = 0.6f;
        [SerializeField] private float driftSpeed = 1.5f;
        [SerializeField] private float driftLegTime = 4f;
        [SerializeField] private float shyRadius = 4f;
        [SerializeField] private float shySpeed = 4f;

        [Header("Glow")]
        [SerializeField] private Light glowLight;
        [SerializeField] private float glowMinIntensity = 1.5f;
        [SerializeField] private float glowMaxIntensity = 4f;
        [SerializeField] private float glowPulseFrequency = 0.8f;

        private FlyPrey fly;
        private Transform hunter;
        private Vector3 centre;
        private Vector3 driftTarget;
        private float angle;
        private float phase;
        private float legTimer;

        private void Awake()
        {
            fly = GetComponent<FlyPrey>();
            angle = Random.Range(0f, 360f);
            phase = Random.Range(0f, Mathf.PI * 2f);
        }

        private void Start()
        {
            DragonflyController dragonfly = FindAnyObjectByType<DragonflyController>();
            if (dragonfly != null) hunter = dragonfly.transform;
            centre = transform.position;
            PickDriftTarget();
        }

        private void Update()
        {
            // On a client the host moves this moth; only the glow pulses here.
            if (fly.IsRemoteCopy)
            {
                PulseGlow(Time.time);
                return;
            }

            if (GameSession.GameplayPaused && !NetSession.IsActive)
            {
                fly.SetExternalVelocity(Vector3.zero);
                return;
            }

            float dt = Time.deltaTime;
            float t = Time.time;
            Vector3 previous = transform.position;

            legTimer -= dt;
            if (legTimer <= 0f) PickDriftTarget();

            float drift = driftSpeed;
            if (hunter != null && (hunter.position - previous).sqrMagnitude < shyRadius * shyRadius)
            {
                // Drift the loop away from the dragonfly, but stay slow enough to stay catchable.
                Vector3 away = previous - hunter.position;
                away.y = 0f;
                driftTarget = centre + away.normalized * loopRadius * 2f;
                drift = shySpeed;
                legTimer = Mathf.Min(legTimer, 1f);
            }
            centre = Vector3.MoveTowards(centre, driftTarget, drift * dt);

            angle += loopSpeedDegrees * dt;
            float rad = angle * Mathf.Deg2Rad;
            Vector3 next = centre + new Vector3(Mathf.Cos(rad) * loopRadius, Mathf.Sin(t * bobFrequency * Mathf.PI * 2f + phase) * bobHeight, Mathf.Sin(rad) * loopRadius);

            Vector3 velocity = dt > 0f ? (next - previous) / dt : Vector3.zero;
            fly.SetExternalVelocity(velocity);
            transform.position = next;
            if (velocity.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(velocity);

            PulseGlow(t);
        }

        private void PulseGlow(float t)
        {
            if (glowLight == null) return;
            float pulse = 0.5f + 0.5f * Mathf.Sin(t * glowPulseFrequency * Mathf.PI * 2f + phase);
            glowLight.intensity = Mathf.Lerp(glowMinIntensity, glowMaxIntensity, pulse);
        }

        private void PickDriftTarget()
        {
            Vector3 c = fly.AreaCentre;
            Vector3 h = fly.AreaHalfSize - new Vector3(loopRadius, bobHeight, loopRadius);
            h = Vector3.Max(h, Vector3.zero);
            driftTarget = c + Vector3.Scale(new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f)), h);
            legTimer = driftLegTime;
        }
    }
}
