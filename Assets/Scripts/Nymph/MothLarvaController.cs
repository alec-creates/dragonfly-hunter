using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Nymph
{
    /// <summary>
    /// The moth larva: a caterpillar crawling through the grass on camera-relative controls (W/A/S/D move relative to
    /// the orbiting <see cref="TopDownCamera"/> and it turns to face where it crawls, Shift for a short scurry). It eats <see cref="LeafFood"/> to grow; once grown, pupating (Interact, from the
    /// moth HUD) molts it in place into the adult moth. A life body, so the live marsh places it in the grass.
    /// </summary>
    public class MothLarvaController : MonoBehaviour, ILifeBody
    {
        [SerializeField] private float crawlSpeed = 2.2f;
        [Tooltip("Degrees per second the larva turns to face the way it crawls.")]
        [SerializeField] private float steerDegreesPerSecond = 420f;
        [Tooltip("Metres per second squared it speeds up and slows down by.")]
        [SerializeField] private float acceleration = 14f;
        [SerializeField] private float scurrySpeed = 4.5f;
        [SerializeField] private float scurryDuration = 0.5f;
        [SerializeField] private float scurryCooldown = 2f;
        [Tooltip("The larva keeps to this box around its habitat zone's centre, on the ground.")]
        [SerializeField] private Vector3 areaHalfSize = new Vector3(10f, 0f, 14f);
        [Tooltip("Height above the ground the larva crawls at. It follows the ground's rises and dips.")]
        [SerializeField] private float groundHeight = 0.15f;

        private readonly RaycastHit[] groundHits = new RaycastHit[8];

        private Vector3 areaCentre;
        private float scurryLeft;
        private float scurryCooldownLeft;
        private Vector3 scurryDirection;
        private bool hasArea;
        private TopDownCamera follow;

        public Vector3 Velocity { get; private set; }
        public float ScurryReadiness => 1f - Mathf.Clamp01(scurryCooldownLeft / scurryCooldown);

        private void Awake() => RigAnimator.Ensure<CrawlWave>(gameObject, transform);

        public void BeginLife(Vector3 position, Quaternion rotation)
        {
            areaCentre = new Vector3(position.x, 0f, position.z);
            // The start point is somewhere in the zone; the zone's real centre is the area's centre when we know it.
            HabitatZone zone = FindZone();
            if (zone != null) areaCentre = zone.transform.position;
            hasArea = true;
            transform.SetPositionAndRotation(new Vector3(position.x, GroundUnder(position) + groundHeight, position.z),
                                             Quaternion.Euler(0f, rotation.eulerAngles.y, 0f));
            Velocity = Vector3.zero;
            scurryLeft = 0f;
            scurryCooldownLeft = 0f;
            follow = FindAnyObjectByType<TopDownCamera>(FindObjectsInactive.Include);
            if (follow != null) follow.SetTarget(transform);
        }

        private static HabitatZone FindZone()
        {
            LiveMarsh marsh = FindAnyObjectByType<LiveMarsh>();
            return marsh != null ? marsh.FindHabitat(SpeciesId.Moth, LifeStageId.Larva) : null;
        }

        private void Update()
        {
            if (GameSession.GameplayPaused)
            {
                Velocity = Vector3.zero;
                return;
            }

            float dt = Time.deltaTime;
            // W crawls where the camera looks and A / D strafe across it; the larva turns to face its travel.
            Vector3 wish = JuvenileOrbit.MoveDirection(NymphInput.Move, TopDownCamera.MoveYaw(follow));

            scurryLeft = Mathf.Max(0f, scurryLeft - dt);
            scurryCooldownLeft = Mathf.Max(0f, scurryCooldownLeft - dt);
            if (scurryCooldownLeft <= 0f && NymphInput.DashPressed)
            {
                scurryLeft = scurryDuration;
                scurryCooldownLeft = scurryCooldown;
                scurryDirection = wish.sqrMagnitude > 0.01f ? wish.normalized : transform.forward;
            }

            Velocity = scurryLeft > 0f
                ? scurryDirection * scurrySpeed
                : Vector3.MoveTowards(Velocity, wish * (crawlSpeed * Traits.Get(Stat.NymphSwimSpeed)), acceleration * dt);
            if (Velocity.sqrMagnitude > 0.0025f)
                transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(Velocity, Vector3.up), steerDegreesPerSecond * dt);
            Vector3 p = transform.position + Velocity * dt;
            if (hasArea)
            {
                p.x = Mathf.Clamp(p.x, areaCentre.x - areaHalfSize.x, areaCentre.x + areaHalfSize.x);
                p.z = Mathf.Clamp(p.z, areaCentre.z - areaHalfSize.z, areaCentre.z + areaHalfSize.z);
            }
            p.y = GroundUnder(p) + groundHeight;
            transform.position = p;
        }

        /// <summary>The ground's height under <paramref name="point"/>: the first solid surface below, skipping this larva.</summary>
        private float GroundUnder(Vector3 point)
        {
            var origin = new Vector3(point.x, point.y + 2f, point.z);
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits, 6f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                Transform hit = groundHits[i].transform;
                if (hit == transform || hit.IsChildOf(transform)) continue;
                if (groundHits[i].point.y > best) best = groundHits[i].point.y;
            }
            return float.IsNegativeInfinity(best) ? 0f : best;
        }
    }
}
