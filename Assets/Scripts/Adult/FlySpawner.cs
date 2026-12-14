using System.Collections.Generic;
using DragonflyHunter.Networking;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Keeps a set number of flies buzzing around the level. Offline it spawns them locally. In a
    /// network session only the host spawns them, as networked objects every player sees; clients
    /// spawn nothing and show the host's flies. Switching between the two clears and refills the area.
    /// </summary>
    public class FlySpawner : MonoBehaviour
    {
        [SerializeField] private FlyPrey flyPrefab;
        [SerializeField] private int targetCount = 6;
        [SerializeField] private float respawnDelay = 2f;
        [SerializeField] private Vector3 areaCentre = new Vector3(0f, 4f, 0f);
        [SerializeField] private Vector3 areaHalfSize = new Vector3(30f, 3.5f, 30f);
        [SerializeField] private float minDistanceFromPlayer = 10f;

        private readonly List<FlyPrey> flies = new List<FlyPrey>();
        private Transform player;
        private float respawnTimer;
        private WorldRole role;
        private bool started;

        private void Start()
        {
            role = NetSession.Role;
            Refill();
            started = true;
        }

        private void Update()
        {
            if (!started) return;

            WorldRole current = NetSession.Role;
            if (current != role)
            {
                role = current;
                Clear();
                Refill();
            }

            if (role == WorldRole.Remote || flies.Count >= targetCount) return;
            respawnTimer -= Time.deltaTime;
            if (respawnTimer <= 0f)
            {
                Spawn();
                respawnTimer = respawnDelay;
            }
        }

        private void Refill()
        {
            if (role == WorldRole.Remote) return;
            DragonflyController dragonfly = FindAnyObjectByType<DragonflyController>(FindObjectsInactive.Include);
            player = dragonfly != null ? dragonfly.transform : null;
            for (int i = 0; i < targetCount; i++) Spawn();
        }

        private void Clear()
        {
            for (int i = 0; i < flies.Count; i++)
            {
                if (flies[i] == null) continue;
                flies[i].Caught -= OnCaught;
                NetSession.Remove(flies[i].gameObject);
            }
            flies.Clear();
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

            // Networked objects must sit at the root; offline flies stay tidy under the spawner.
            Transform parent = role == WorldRole.Offline ? transform : null;
            FlyPrey fly = Instantiate(flyPrefab, position, Quaternion.identity, parent);
            fly.Configure(areaCentre, areaHalfSize);
            fly.Caught += OnCaught;
            flies.Add(fly);
            NetSession.SpawnIfAuthority(fly.gameObject);
        }

        private void OnCaught(FlyPrey fly)
        {
            fly.Caught -= OnCaught;
            flies.Remove(fly);
            respawnTimer = respawnDelay;
        }
    }
}
