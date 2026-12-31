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
    /// In a generated marsh most flies (<see cref="MarshHotspots.SpawnShare"/>) appear round the hotspots inside this
    /// spawner's area (pond banks, big logs and rocks) and keep to a small box there, so the action gathers at landmarks.
    /// There a far-off fly also moves ahead of a dragonfly player who is flying into an empty stretch
    /// (<see cref="PreyRefill"/>), another moves to the apex territory when it runs short
    /// (<see cref="MarshHotspots.TerritoryFlies"/>), and a fly due to grow back waits until no player would see it appear. How many common
    /// flies are kept there and how fast they grow back follow the number of living player dragonflies
    /// (<see cref="PreySupply"/>).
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

        [Tooltip("Half size, in metres, of the box a fly that spawned at a hotspot keeps to (capped by the area).")]
        [SerializeField] private float hotspotRoamHalfSize = 9f;

        /// <summary>Seconds between handing the regrowth planner where each living fly has flown to.</summary>
        private const float TrackSeconds = 0.5f;
        /// <summary>
        /// Seconds between two flies this spawner sends to the apex territory. With three areas sending, a crowned dragonfly
        /// is fed but cannot empty the marsh in one sitting.
        /// </summary>
        private const float TerritorySeconds = 15f;
        private const int ArrivalTries = 6;

        private readonly List<FlyPrey> flies = new List<FlyPrey>();
        private readonly List<Vector2> hotspots = new List<Vector2>();
        // One slot per fly the spawner keeps: the living fly in it, or null while it grows back.
        private FlyPrey[] slots = new FlyPrey[0];
        private FoodRegrowth regrowth;
        // The ground (X/Z) flies may be moved to: this area and every hotspot of the marsh.
        private Rect marshLimits;
        // The middle of the apex territory (X/Z).
        private Vector2 territory;
        private float nextTerritoryFly;
        private int nextHotspot;
        private int fliesKept;
        // True in a generated marsh for common flies, with or without a hotspot in this area.
        private bool scalesWithPlayers;
        // Regrowth runs on its own clock, so more hungry dragonflies can hurry it.
        private float regrowClock;
        private float regrowRate = 1f;
        private float lastRegrowTick;
        private Transform player;
        private float respawnTimer;
        private float trackTimer;
        private WorldRole role;
        private bool started;

        private void Start()
        {
            role = NetSession.Role;
            fliesKept = targetCount;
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

            if (flies.Count >= fliesKept) return;
            respawnTimer -= Time.deltaTime;
            if (respawnTimer <= 0f)
            {
                Spawn(RandomPoint());
                respawnTimer = respawnDelay;
            }
        }

        /// <summary>
        /// The marsh's hotspots (world X/Z); those inside this spawner's area draw most of its flies from now on. The
        /// flies already out are replaced so the new spread shows at once. Null or empty spreads them over the area again.
        /// <paramref name="territoryMiddle"/> is the hotspot every area keeps stocked, wherever it lies.
        /// </summary>
        public void UseHotspots(IReadOnlyList<Vector2> spots, Vector2 territoryMiddle)
        {
            territory = territoryMiddle;
            nextTerritoryFly = 0f;
            hotspots.Clear();
            marshLimits = new Rect(areaCentre.x - areaHalfSize.x, areaCentre.z - areaHalfSize.z, areaHalfSize.x * 2f, areaHalfSize.z * 2f);
            if (spots != null)
            {
                for (int i = 0; i < spots.Count; i++)
                {
                    Vector2 p = spots[i];
                    marshLimits.min = Vector2.Min(marshLimits.min, p);
                    marshLimits.max = Vector2.Max(marshLimits.max, p);
                }
                // A territory fly's whole box must fit, or it would be nudged out of the circle and another sent after it.
                Vector2 box = Vector2.one * hotspotRoamHalfSize;
                marshLimits.min = Vector2.Min(marshLimits.min, territory - box);
                marshLimits.max = Vector2.Max(marshLimits.max, territory + box);
                MarshHotspots.InArea(spots, areaCentre, areaHalfSize, hotspots);
            }
            nextHotspot = Mathf.Max(0, MarshHotspots.Pick(Random.value, hotspots.Count));
            scalesWithPlayers = spots != null && flyPrefab != null &&
                PreySupply.Scales(spots.Count, flyPrefab.GetComponentInChildren<RarePreyGene>(true) != null);
            fliesKept = targetCount;
            regrowRate = 1f;
            if (!started || role == WorldRole.Remote) return;
            Clear();
            Refill();
        }

        private void Refill()
        {
            if (role == WorldRole.Remote) return;
            DragonflyController dragonfly = FindAnyObjectByType<DragonflyController>(FindObjectsInactive.Include);
            player = dragonfly != null ? dragonfly.transform : null;
            regrowth = FoodRegrowth.From(FoodRegrowthSettings.Load(),
                new SeededNpcRandom(Mathf.RoundToInt(areaCentre.x * 31f + areaCentre.z * 17f + areaHalfSize.x * 7f) ^ (flyPrefab != null ? flyPrefab.name.Length : 0)));
            MatchSupplyToPlayers();
            lastRegrowTick = Time.time;
            slots = new FlyPrey[Mathf.Max(0, fliesKept)];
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

        /// <summary>
        /// Tells the planner where living flies are (for the area caps), grows back any that are due and out of sight, then
        /// fills an empty stretch ahead of a player.
        /// </summary>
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
            MatchSupplyToPlayers();
            regrowClock += (Time.time - lastRegrowTick) * regrowRate;
            lastRegrowTick = Time.time;
            regrowth.Tick(regrowClock, null);
            // When a dragonfly leaves, the extra flies are not taken away: they just stop coming back once eaten.
            for (int i = 0; i < slots.Length && flies.Count < fliesKept; i++)
            {
                if (slots[i] != null || !regrowth.IsAlive(i)) continue;
                Vector3 position = ClampToReach(regrowth.PositionOf(i));
                if (HiddenFromPlayers(position)) slots[i] = Spawn(position);
            }
            if (!scalesWithPlayers) return;
            StockTerritory();
            RefillAhead();
        }

        /// <summary>
        /// Moves one far-off common fly into the apex territory while it has too few. It appears out of every player's sight
        /// and flies in.
        /// </summary>
        private void StockTerritory()
        {
            if (Time.time < nextTerritoryFly || CountTerritoryFlies() >= MarshHotspots.TerritoryFlies) return;
            int slot = FarthestFly();
            if (slot < 0) return;
            for (int attempt = 0; attempt < ArrivalTries; attempt++)
            {
                Vector2 point = MarshHotspots.ArrivalPoint(territory, Random.value, Random.value);
                var position = new Vector3(point.x, areaCentre.y + Random.Range(-1f, 1f) * areaHalfSize.y, point.y);
                if (!HiddenFromPlayers(position)) continue;
                MoveFly(slot, position, new Vector3(territory.x, position.y, territory.y));
                nextTerritoryFly = Time.time + TerritorySeconds;
                return;
            }
        }

        private int CountTerritoryFlies()
        {
            int count = 0;
            IReadOnlyList<FlyPrey> all = FlyPrey.Active;
            for (int i = 0; i < all.Count; i++)
            {
                if (IsTerritoryFly(all[i])) count++;
            }
            return count;
        }

        // Moths and rare flies move themselves: only the easy flies are counted on to feed a dragonfly.
        private bool IsTerritoryFly(FlyPrey fly) =>
            !fly.IsGone && !fly.UsesCustomMovement && MarshHotspots.LivesInTerritory(new Vector2(fly.AreaCentre.x, fly.AreaCentre.z), territory);

        /// <summary>Sets how many flies to keep and how fast they regrow, and opens slots for any extra ones.</summary>
        private void MatchSupplyToPlayers()
        {
            if (!scalesWithPlayers) return;
            int dragonflies = 0;
            IReadOnlyList<IMarshBug> bugs = MarshBugs.All;
            for (int i = 0; i < bugs.Count; i++)
            {
                if (bugs[i].IsPlayerControlled && bugs[i].IsHuntable && bugs[i].Species == SpeciesId.Dragonfly) dragonflies++;
            }
            FoodRegrowthTuning tuning = regrowth.TuningFor(FoodKind.Fly);
            regrowRate = PreySupply.RegrowRate(dragonflies, (tuning.MinDelay + tuning.MaxDelay) * 0.5f);
            fliesKept = Mathf.Max(targetCount, PreySupply.FliesPerArea(dragonflies));
            if (regrowth.Count == 0 || slots.Length >= fliesKept) return;

            int had = slots.Length;
            System.Array.Resize(ref slots, fliesKept);
            for (int i = had; i < slots.Length; i++) regrowth.Add(FoodKind.Fly, RandomPoint());
        }

        /// <summary>
        /// Moves at most one far-off common fly in front of a dragonfly player whose way ahead holds nothing to eat.
        /// Every spawner checks in turn and counts all prey, so one that has already answered is not doubled.
        /// </summary>
        private void RefillAhead()
        {
            IReadOnlyList<IMarshBug> bugs = MarshBugs.All;
            for (int i = 0; i < bugs.Count; i++)
            {
                IMarshBug bug = bugs[i];
                if (!bug.IsPlayerControlled || !bug.IsHuntable || bug.Species != SpeciesId.Dragonfly) continue;
                Vector3 at = bug.Body.position;
                Vector3 velocity = bug.Velocity;
                var flat = new Vector2(at.x, at.z);
                var heading = new Vector2(velocity.x, velocity.z);
                if (heading.sqrMagnitude < 1f)
                {
                    Vector3 forward = bug.Body.forward;
                    heading = new Vector2(forward.x, forward.z);
                }
                if (HasPrey(PreyRefill.StretchAhead(flat, heading, marshLimits))) continue;

                int slot = FarthestFly();
                if (slot < 0) return;
                if (!PreyRefill.TryPoint(flat, heading, marshLimits, Random.value, Random.value, out Vector2 point)) continue;
                var position = new Vector3(point.x, areaCentre.y + Random.Range(-1f, 1f) * areaHalfSize.y, point.y);
                if (!HiddenFromPlayers(position)) continue;
                MoveFly(slot, position, position);
                return;
            }
        }

        private static bool HasPrey(Vector2 stretch)
        {
            IReadOnlyList<FlyPrey> all = FlyPrey.Active;
            for (int i = 0; i < all.Count; i++)
            {
                Vector3 p = all[i].transform.position;
                if (!all[i].IsGone && PreyRefill.Counts(new Vector2(p.x, p.z), stretch)) return true;
            }
            return false;
        }

        /// <summary>
        /// The living common fly farthest from every player, or -1 when none is past the donor distance. The apex territory
        /// gives none up unless it has more than its share.
        /// </summary>
        private int FarthestFly()
        {
            int best = -1;
            float bestSqr = PreyRefill.DonorDistance * PreyRefill.DonorDistance;
            bool keepTerritory = CountTerritoryFlies() <= MarshHotspots.TerritoryFlies;
            IReadOnlyList<IMarshBug> bugs = MarshBugs.All;
            for (int i = 0; i < slots.Length; i++)
            {
                if (slots[i] == null || slots[i].IsRare || (keepTerritory && IsTerritoryFly(slots[i]))) continue;
                Vector3 p = slots[i].transform.position;
                float nearest = float.MaxValue;
                for (int b = 0; b < bugs.Count; b++)
                {
                    if (bugs[b].IsPlayerControlled) nearest = Mathf.Min(nearest, (bugs[b].Body.position - p).sqrMagnitude);
                }
                if (nearest <= bestSqr) continue;
                bestSqr = nearest;
                best = i;
            }
            return best;
        }

        // A new fly instead of a teleport: clients would see a moved one streak across the marsh. It roams round home.
        private void MoveFly(int slot, Vector3 position, Vector3 home)
        {
            FlyPrey old = slots[slot];
            old.Caught -= OnCaught;
            flies.Remove(old);
            NetSession.Remove(old.gameObject);
            LocalBox(home, out Vector3 centre, out Vector3 half);
            slots[slot] = Spawn(position, centre, half);
            regrowth.SetPosition(slot, position);
        }

        private bool HiddenFromPlayers(Vector3 position)
        {
            IReadOnlyList<IMarshBug> bugs = MarshBugs.All;
            for (int i = 0; i < bugs.Count; i++)
            {
                if (bugs[i].IsPlayerControlled &&
                    !SpawnSight.IsHidden(position, bugs[i].Body.position, bugs[i].Body.forward, minDistanceFromPlayer)) return false;
            }
            return true;
        }

        private Vector3 RandomPoint()
        {
            if (MarshHotspots.GoesToHotspot(Random.value, hotspots.Count)) return HotspotPoint();
            Vector3 position = areaCentre;
            for (int attempt = 0; attempt < 10; attempt++)
            {
                position = areaCentre + Vector3.Scale(new Vector3(
                    Random.Range(-1f, 1f), Random.Range(-1f, 1f), Random.Range(-1f, 1f)), areaHalfSize);
                if (player == null || Vector3.Distance(position, player.position) >= minDistanceFromPlayer) break;
            }
            return position;
        }

        // Round a hotspot, at the area's flying heights. Players are not avoided: the hotspot is where they should find food.
        private Vector3 HotspotPoint()
        {
            // Each in turn, so no hotspot is left without prey by chance.
            Vector2 spot = hotspots[nextHotspot];
            nextHotspot = (nextHotspot + 1) % hotspots.Count;
            Vector2 flat = MarshLayoutQueries.PointInZone(new MarshSpawnZone(spot, MarshHotspots.SpawnRadius), Random.value, Random.value);
            return ClampToArea(new Vector3(flat.x, areaCentre.y + Random.Range(-1f, 1f) * areaHalfSize.y, flat.y));
        }

        // A fly near a hotspot keeps to a small box round where it appeared; elsewhere it roams the whole area.
        private void RoamBox(Vector3 at, out Vector3 centre, out Vector3 half)
        {
            if (scalesWithPlayers && ClampToArea(at) != at)
            {
                LocalBox(at, out centre, out half);
                return;
            }
            centre = areaCentre;
            half = areaHalfSize;
            for (int i = 0; i < hotspots.Count; i++)
            {
                Vector2 spot = hotspots[i];
                float dx = at.x - spot.x;
                float dz = at.z - spot.y;
                if (dx * dx + dz * dz > MarshHotspots.SpawnRadius * MarshHotspots.SpawnRadius) continue;
                half = new Vector3(Mathf.Min(hotspotRoamHalfSize, areaHalfSize.x), areaHalfSize.y, Mathf.Min(hotspotRoamHalfSize, areaHalfSize.z));
                Vector3 min = areaCentre - areaHalfSize + half;
                Vector3 max = areaCentre + areaHalfSize - half;
                centre = new Vector3(Mathf.Clamp(spot.x, min.x, max.x), areaCentre.y, Mathf.Clamp(spot.y, min.z, max.z));
                return;
            }
        }

        /// <summary>A small box round <paramref name="at"/>, inside the marsh, for a fly placed away from this area's hotspots.</summary>
        private void LocalBox(Vector3 at, out Vector3 centre, out Vector3 half)
        {
            half = new Vector3(hotspotRoamHalfSize, areaHalfSize.y, hotspotRoamHalfSize);
            centre = new Vector3(
                Mathf.Clamp(at.x, marshLimits.xMin + half.x, marshLimits.xMax - half.x), areaCentre.y,
                Mathf.Clamp(at.z, marshLimits.yMin + half.z, marshLimits.yMax - half.z));
        }

        // A fly moved ahead of a player regrows where it was eaten, even outside this spawner's own area.
        private Vector3 ClampToReach(Vector3 point)
        {
            if (!scalesWithPlayers) return ClampToArea(point);
            return new Vector3(
                Mathf.Clamp(point.x, marshLimits.xMin, marshLimits.xMax),
                Mathf.Clamp(point.y, areaCentre.y - areaHalfSize.y, areaCentre.y + areaHalfSize.y),
                Mathf.Clamp(point.z, marshLimits.yMin, marshLimits.yMax));
        }

        private Vector3 ClampToArea(Vector3 point)
        {
            Vector3 min = areaCentre - areaHalfSize;
            Vector3 max = areaCentre + areaHalfSize;
            return new Vector3(Mathf.Clamp(point.x, min.x, max.x), Mathf.Clamp(point.y, min.y, max.y), Mathf.Clamp(point.z, min.z, max.z));
        }

        private FlyPrey Spawn(Vector3 position)
        {
            RoamBox(position, out Vector3 roamCentre, out Vector3 roamHalf);
            return Spawn(position, roamCentre, roamHalf);
        }

        private FlyPrey Spawn(Vector3 position, Vector3 roamCentre, Vector3 roamHalf)
        {
            if (flyPrefab == null) return null;

            // Networked objects must sit at the root; offline flies stay tidy under the spawner.
            Transform parent = role == WorldRole.Offline ? transform : null;
            FlyPrey fly = Instantiate(flyPrefab, position, Quaternion.identity, parent);
            fly.Configure(roamCentre, roamHalf);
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
                regrowth.Eat(i, regrowClock, fly.transform.position);
                return;
            }
        }
    }
}
