using System.Collections.Generic;
using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Keeps a set number of flies buzzing around the level. Offline it spawns them locally. In a
    /// network session only the host spawns them, as networked objects every player sees; clients
    /// spawn nothing and show the host's flies. Switching between the two clears and refills the area.
    /// A caught fly grows back near where it was caught after the food regrowth delay (<see cref="FoodRegrowthSettings"/>,
    /// about a minute or two), never past the per-area cap, so a hunted patch empties for a while and the marsh never floods.
    /// </summary>
    public class FlySpawner : MonoBehaviour
    {
        [SerializeField] private FlyPrey flyPrefab;
        [SerializeField] private int targetCount = 6;
        [Tooltip("Seconds before a caught fly is replaced when regrowth is off.")]
        [SerializeField] private float respawnDelay = 2f;
        [Tooltip("A caught fly grows back near where it was caught after the food regrowth delay. Off: replaced anywhere after the respawn delay.")]
        [SerializeField] private bool regrowNearCatch = true;
        [SerializeField] private Vector3 areaCentre = new Vector3(0f, 4f, 0f);
        [SerializeField] private Vector3 areaHalfSize = new Vector3(30f, 3.5f, 30f);
        [SerializeField] private float minDistanceFromPlayer = 10f;

        /// <summary>Seconds between handing the regrowth planner where each living fly has flown to.</summary>
        private const float TrackSeconds = 0.5f;

        private readonly List<FlyPrey> flies = new List<FlyPrey>();
        private readonly List<int> regrown = new List<int>();
        // One slot per fly the spawner keeps: the living fly in it, or null while it grows back.
        private FlyPrey[] slots = new FlyPrey[0];
        private FoodRegrowth regrowth;
        private Transform player;
        private float respawnTimer;
        private float trackTimer;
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

            if (role == WorldRole.Remote) return;
            if (regrowNearCatch)
            {
                TickRegrowth();
                return;
            }

            if (flies.Count >= targetCount) return;
            respawnTimer -= Time.deltaTime;
            if (respawnTimer <= 0f)
            {
                Spawn(RandomPoint());
                respawnTimer = respawnDelay;
            }
        }

        private void Refill()
        {
            if (role == WorldRole.Remote) return;
            DragonflyController dragonfly = FindAnyObjectByType<DragonflyController>(FindObjectsInactive.Include);
            player = dragonfly != null ? dragonfly.transform : null;
            regrowth = FoodRegrowth.From(FoodRegrowthSettings.Load(),
                new SeededNpcRandom(Mathf.RoundToInt(areaCentre.x * 31f + areaCentre.z * 17f + areaHalfSize.x * 7f) ^ (flyPrefab != null ? flyPrefab.name.Length : 0)));
            slots = new FlyPrey[Mathf.Max(0, targetCount)];
            for (int i = 0; i < slots.Length; i++)
            {
                Vector3 position = RandomPoint();
                int slot = regrowth.Add(FoodKind.Fly, position);
                slots[slot] = Spawn(position);
            }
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
            for (int i = 0; i < slots.Length; i++) slots[i] = null;
        }

        /// <summary>Tells the planner where living flies are (for the area caps), then grows back any that are due.</summary>
        private void TickRegrowth()
        {
            if (regrowth == null) return;
            trackTimer -= Time.deltaTime;
            if (trackTimer > 0f) return;
            trackTimer = TrackSeconds;

            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] != null) regrowth.SetPosition(i, slots[i].transform.position);
            }
            if (regrowth.Tick(Time.time, regrown) == 0) return;
            for (int i = 0; i < regrown.Count; i++)
            {
                int slot = regrown[i];
                slots[slot] = Spawn(ClampToArea(regrowth.PositionOf(slot)));
            }
        }

        private Vector3 RandomPoint()
        {
            Vector3 position = areaCentre;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                position = areaCentre + Vector3.Scale(new Vector3(
                    Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f)), areaHalfSize);
                if (player == null || Vector3.Distance(position, player.position) >= minDistanceFromPlayer) break;
            }
            return position;
        }

        private Vector3 ClampToArea(Vector3 point)
        {
            Vector3 min = areaCentre - areaHalfSize;
            Vector3 max = areaCentre + areaHalfSize;
            return new Vector3(Mathf.Clamp(point.x, min.x, max.x), Mathf.Clamp(point.y, min.y, max.y), Mathf.Clamp(point.z, min.z, max.z));
        }

        private FlyPrey Spawn(Vector3 position)
        {
            if (flyPrefab == null) return null;

            // Networked objects must sit at the root; offline flies stay tidy under the spawner.
            Transform parent = role == WorldRole.Offline ? transform : null;
            FlyPrey fly = Instantiate(flyPrefab, position, Quaternion.identity, parent);
            fly.Configure(areaCentre, areaHalfSize);
            fly.Caught += OnCaught;
            flies.Add(fly);
            NetSession.SpawnIfAuthority(fly.gameObject);
            return fly;
        }

        private void OnCaught(FlyPrey fly)
        {
            fly.Caught -= OnCaught;
            flies.Remove(fly);
            respawnTimer = respawnDelay;
            if (regrowth == null) return;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] != fly) continue;
                slots[i] = null;
                regrowth.Eat(i, Time.time, fly.transform.position);
                return;
            }
        }
    }
}
