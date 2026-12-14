using UnityEngine;

namespace DragonflyHunter.Nymph
{
    /// <summary>
    /// Keeps a set number of prey alive in the pond. Spawns new prey at random spots around this
    /// spawner's position (the pond centre), never too close to the nymph, after a short delay when one is caught.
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

        private NymphController player;
        private int aliveCount;
        private float respawnTimer;

        private void Start()
        {
            player = NymphController.FindInScene();

            for (int i = 0; i < targetCount; i++) Spawn();
        }

        private void Update()
        {
            if (aliveCount >= targetCount) return;

            respawnTimer -= Time.deltaTime;
            if (respawnTimer <= 0f)
            {
                Spawn();
                respawnTimer = respawnDelay;
            }
        }

        private void Spawn()
        {
            if (preyPrefab == null) return;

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

            Prey prey = Instantiate(preyPrefab, position, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f), transform);
            prey.ArenaCentre = centre;
            prey.Caught += OnPreyCaught;
            aliveCount++;
        }

        private void OnPreyCaught(Prey prey)
        {
            prey.Caught -= OnPreyCaught;
            aliveCount--;
            respawnTimer = respawnDelay;
        }
    }
}
