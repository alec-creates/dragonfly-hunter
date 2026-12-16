using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Nymph
{
    /// <summary>
    /// The moth larva: a caterpillar crawling through the grass on tank controls (W/S to crawl, A/D to turn,
    /// Shift for a short scurry). It eats <see cref="LeafFood"/> to grow; once grown, pupating (Interact, from the
    /// moth HUD) molts it in place into the adult moth. A life body, so the live marsh places it in the grass.
    /// </summary>
    public class MothLarvaController : MonoBehaviour, ILifeBody
    {
        [SerializeField] private float crawlSpeed = 2.2f;
        [SerializeField] private float turnDegreesPerSecond = 160f;
        [SerializeField] private float backwardMultiplier = 0.5f;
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
        private bool hasArea;

        public Vector3 Velocity { get; private set; }
        public float ScurryReadiness => 1f - Mathf.Clamp01(scurryCooldownLeft / scurryCooldown);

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
            TopDownCamera follow = FindAnyObjectByType<TopDownCamera>(FindObjectsInactive.Include);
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
            Vector2 move = NymphInput.Move;
            transform.Rotate(0f, move.x * turnDegreesPerSecond * dt, 0f);

            scurryLeft = Mathf.Max(0f, scurryLeft - dt);
            scurryCooldownLeft = Mathf.Max(0f, scurryCooldownLeft - dt);
            if (scurryCooldownLeft <= 0f && NymphInput.DashPressed)
            {
                scurryLeft = scurryDuration;
                scurryCooldownLeft = scurryCooldown;
            }

            float speed = scurryLeft > 0f ? scurrySpeed : crawlSpeed * Traits.Get(Stat.NymphSwimSpeed);
            float forward = scurryLeft > 0f ? 1f : (move.y >= 0f ? move.y : move.y * backwardMultiplier);
            Velocity = transform.forward * (forward * speed);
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
