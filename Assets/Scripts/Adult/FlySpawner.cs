using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>Keeps a set number of flies buzzing around the test level.</summary>
    public class FlySpawner : MonoBehaviour
    {
        [SerializeField] private FlyPrey flyPrefab;
        [SerializeField] private int targetCount = 6;
        [SerializeField] private float respawnDelay = 2f;
        [SerializeField] private Vector3 areaCentre = new Vector3(0f, 4f, 0f);
        [SerializeField] private Vector3 areaHalfSize = new Vector3(30f, 3.5f, 30f);
        [SerializeField] private float minDistanceFromPlayer = 10f;

        private Transform player;
        private int alive;
        private float respawnTimer;

        private void Start()
        {
            DragonflyController dragonfly = FindFirstObjectByType<DragonflyController>();
            if (dragonfly != null) player = dragonfly.transform;
            for (int i = 0; i < targetCount; i++) Spawn();
        }

        private void Update()
        {
            if (alive >= targetCount) return;
            respawnTimer -= Time.deltaTime;
            if (respawnTimer <= 0f)
            {
                Spawn();
                respawnTimer = respawnDelay;
            }
        }

        private void Spawn()
        {
            if (flyPrefab == null) return;

            Vector3 position = areaCentre;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                position = areaCentre + Vector3.Scale(new Vector3(
                    Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f)), areaHalfSize);
                if (player == null || Vector3.Distance(position, player.position) >= minDistanceFromPlayer) break;
            }

            FlyPrey fly = Instantiate(flyPrefab, position, Quaternion.identity, transform);
            fly.Configure(areaCentre, areaHalfSize);
            fly.Caught += OnCaught;
            alive++;
        }

        private void OnCaught(FlyPrey fly)
        {
            fly.Caught -= OnCaught;
            alive--;
            respawnTimer = respawnDelay;
        }
    }
}
