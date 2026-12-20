using System.Collections.Generic;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Nymph
{
    /// <summary>
    /// Keeps a set number of prey alive in the pond. While the nymph is in play, new prey appear in small schools on a
    /// ring round it (<see cref="FeedingFrenzyPlacement"/>), never too close, and prey that drift far from it are moved
    /// back to a fresh school, so the feeding frenzy never turns into searching an empty pond. Every spot stays inside
    /// the box round this spawner's position (the pond centre). Without a nymph in play prey scatter over that box.
    /// </summary>
    public class PreySpawner : MonoBehaviour
    {
        [SerializeField] private Prey preyPrefab;
        [SerializeField] private int targetCount = 8;
        [SerializeField] private float respawnDelay = 1.5f;
        [SerializeField] private float spawnHalfSize = 12f;
        [SerializeField] private float minDistanceFromPlayer = 5f;
        [Tooltip("Height above this spawner's position.")]
        [SerializeField] private float spawnHeight = 0.5f;

        [Header("Feeding frenzy")]
        [Tooltip("Schools spawn round the nymph instead of anywhere in the pond.")]
        [SerializeField] private bool clusterNearPlayer = true;
        [Tooltip("Farthest a school's centre spawns from the nymph. The nearest is Min Distance From Player, capped below this.")]
        [SerializeField] private float clusterRingMax = 8f;
        [Tooltip("Prey in one school spawn within this many metres of its centre.")]
        [SerializeField] private float clusterSpread = 1.6f;
        [Tooltip("How many prey spawn round one school centre before the next school is picked.")]
        [SerializeField, Min(1)] private int clusterSize = 3;
        [Tooltip("Prey farther than this from the nymph are moved back to a school near it.")]
        [SerializeField] private float strandedDistance = 15f;
        [Tooltip("Seconds between checks for stranded prey.")]
        [SerializeField] private float strandedCheckSeconds = 1f;

        private readonly List<Prey> alive = new List<Prey>();
        private NymphController player;
        private float respawnTimer;
        private float strandedTimer;
        private Vector2 clusterCentre;
        private int clusterLeft;

        private void Start()
        {
            player = NymphController.FindInScene();

            for (int i = 0; i < targetCount; i++) Spawn();
        }

        private void Update()
        {
            ReturnStranded();
            if (alive.Count >= targetCount) return;

            respawnTimer -= Time.deltaTime;
            if (respawnTimer <= 0f)
            {
                Spawn();
                respawnTimer = respawnDelay;
            }
        }

        private bool Clustering => clusterNearPlayer && NymphController.IsInPlay(player);

        private void Spawn()
        {
            if (preyPrefab == null) return;

            Prey prey = Instantiate(preyPrefab, PickSpot(), Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), transform);
            prey.ArenaCentre = transform.position;
            prey.Caught += OnPreyCaught;
            alive.Add(prey);
        }

        private Vector3 PickSpot()
        {
            if (Clustering) return OnPondPlane(NextClusterPoint());

            Vector3 centre = transform.position;
            Vector3 position = centre;
            bool avoid = NymphController.IsInPlay(player);
            for (int attempt = 0; attempt < 10; attempt++)
            {
                position = centre + new Vector3(
                    Random.Range(-spawnHalfSize, spawnHalfSize),
                    spawnHeight,
                    Random.Range(-spawnHalfSize, spawnHalfSize));

                if (!avoid || Vector3.Distance(position, player.transform.position) >= minDistanceFromPlayer) break;
            }
            return position;
        }

        // The next member of the current school, starting a new school round the nymph when this one is full.
        private Vector2 NextClusterPoint()
        {
            Vector3 at = player.transform.position;
            if (clusterLeft <= 0)
            {
                float ringMin = Mathf.Min(minDistanceFromPlayer, clusterRingMax);
                clusterCentre = FeedingFrenzyPlacement.ClusterCentre(new Vector2(at.x, at.z), ringMin, clusterRingMax, Random.value, Random.value);
                clusterLeft = clusterSize;
            }
            clusterLeft--;
            Vector2 point = FeedingFrenzyPlacement.Member(clusterCentre, clusterSpread, Random.value, Random.value);
            Vector3 c = transform.position;
            return FeedingFrenzyPlacement.ClampToBox(point, new Vector2(c.x, c.z), new Vector2(spawnHalfSize, spawnHalfSize));
        }

        private Vector3 OnPondPlane(Vector2 point) => new Vector3(point.x, transform.position.y + spawnHeight, point.y);

        // Prey that swam far from the nymph rejoin a school near it. Out there they are out of view, so the move is unseen.
        private void ReturnStranded()
        {
            if (!Clustering) return;
            strandedTimer -= Time.deltaTime;
            if (strandedTimer > 0f) return;
            strandedTimer = strandedCheckSeconds;

            Vector3 at = player.transform.position;
            var nymph = new Vector2(at.x, at.z);
            for (int i = alive.Count - 1; i >= 0; i--)
            {
                Prey prey = alive[i];
                if (prey == null)
                {
                    alive.RemoveAt(i);
                    continue;
                }
                Vector3 p = prey.transform.position;
                if (FeedingFrenzyPlacement.IsStranded(new Vector2(p.x, p.z), nymph, strandedDistance))
                    prey.Relocate(OnPondPlane(NextClusterPoint()));
            }
        }

        private void OnPreyCaught(Prey prey)
        {
            prey.Caught -= OnPreyCaught;
            alive.Remove(prey);
            respawnTimer = respawnDelay;
        }
    }
}
