using System;
using System.Collections.Generic;
using DragonflyHunter.Core;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Spawns and removes NPC bugs when <see cref="EcosystemDirector"/> asks, and only where the world is decided:
    /// offline as local objects, on the host as networked objects every client sees. Clients spawn nothing.
    /// Each species has a prefab and the habitat it lives in. An NPC that dies is replaced only after its species'
    /// respawn cooldown, each death on its own clock, so steady predation still lets the population refill. Switching between offline and online clears the marsh
    /// and the next plan refills it, the same way the fly spawners do.
    /// In a generated marsh (<see cref="UseSpawnZones"/>) NPCs appear in the layout's spawn zones instead: each picks a
    /// zone, starts at its habitat's height above the ground there, and makes its home at that
    /// zone, just inside the playable area (<see cref="MarshLayoutQueries.NpcArea"/>). That is the home its
    /// <see cref="NpcAiDriver"/> hands the <see cref="NpcAiBrain"/>, so each NPC patrols and holds territory in its zone.
    /// Most of them (<see cref="MarshHotspots.SpawnShare"/>) appear round the marsh's hotspots instead (pond banks, the big
    /// logs and rocks) and patrol there, so an adult flying between landmarks keeps running into prey and threats. A mantis
    /// waits beside a perch (a log, a rock or a reed bed) instead, so landing is a risk. While a bug wears the crown,
    /// a moth is sent to the apex territory now and then (<see cref="TerritoryStock"/>), so a mantis that holds it can feed there. An NPC never appears where a player would see it (<see cref="SpawnSight"/>): with no hidden spot the next plan tries again.
    /// </summary>
    public class MarshNpcSpawner : MonoBehaviour, INpcSpawner
    {
        [Serializable]
        private struct Habitat
        {
            public SpeciesId species;
            public NpcBug prefab;
            [Tooltip("The habitat the NPCs live in. Its position is the centre of their area.")]
            public HabitatZone zone;
            [Tooltip("Half the size of the area the NPCs keep to, around the zone's position.")]
            public Vector3 areaHalfSize;
            [Tooltip("Optional NPC AI tuning for this species. Empty uses the prefab driver's profile, or the code defaults.")]
            public NpcAiProfile aiProfile;
        }

        [SerializeField] private EcosystemDirector director;
        [SerializeField] private Habitat[] habitats = Array.Empty<Habitat>();
        [Tooltip("New NPCs appear at least this far from every player.")]
        [SerializeField] private float minDistanceFromPlayers = 12f;

        private readonly List<NpcBug>[] live = new List<NpcBug>[SpeciesCatalog.Count];
        // Per species, when each recent death's replacement may spawn. Small fixed rings: no allocation while playing.
        private const int MaxPendingDeaths = 16;
        private readonly float[,] deathClocks = new float[SpeciesCatalog.Count, MaxPendingDeaths];
        private readonly int[] pendingDeaths = new int[SpeciesCatalog.Count];
        private Action<NpcBug> onRemoved;
        private MarshLayout layout;
        private readonly List<Vector2> hotspots = new List<Vector2>();
        private readonly List<MarshSpawnZone> perches = new List<MarshSpawnZone>();
        // Per species, the hotspot (or perch) its next spawn goes to: each in turn, so none is left empty by chance.
        private readonly int[] nextPlace = new int[SpeciesCatalog.Count];
        private WorldRole role;
        private int spawned;
        private TerritoryStock stock;
        private float nextStockCheck;
        private const float StockCheckSeconds = 0.5f;

        // A client cannot tell a cull from a kill and shows a corpse this close, so culls wait for the players to move on.
        // The margin covers the camera behind the body and how far a player flies before the news arrives.
        private const float CullDistance = SpawnSight.ClearDistance + 10f;
        /// <summary>A crowded marsh still gets back to its numbers: past this many seconds a cull goes ahead anyway.</summary>
        private const float MaxCullWait = 20f;
        /// <summary>No cull asked for in this long: the next one starts a new wait. Longer than the time between two plans.</summary>
        private const float CullForgetSeconds = 10f;
        private readonly float[] cullAskedAt = new float[SpeciesCatalog.Count];
        private readonly float[] cullWaitingSince = new float[SpeciesCatalog.Count];

        /// <summary>
        /// NPCs now appear in <paramref name="generated"/>'s spawn zones (null goes back to the habitat boxes). Any NPCs
        /// already out are cleared, and the next plan refills the marsh. <paramref name="territoryStock"/> says when the apex
        /// territory gets a moth out of turn.
        /// </summary>
        public void UseSpawnZones(MarshLayout generated, TerritoryStock territoryStock)
        {
            layout = generated;
            stock = territoryStock;
            MarshHotspots.Collect(layout, hotspots);
            MarshHotspots.CollectPerches(layout, perches);
            for (int i = 0; i < nextPlace.Length; i++) nextPlace[i] = UnityEngine.Random.Range(0, 1000);
            Clear();
        }

        /// <summary>Live NPCs of one species on this machine, for tests and debugging.</summary>
        public IReadOnlyList<NpcBug> Live(SpeciesId species) => live[(int)species];

        private void Awake()
        {
            for (int i = 0; i < live.Length; i++) live[i] = new List<NpcBug>();
            onRemoved = OnRemoved;
            role = NetSession.Role;
        }

        private void OnEnable()
        {
            if (director != null) director.Spawner = this;
        }

        private void OnDisable()
        {
            if (director != null && ReferenceEquals(director.Spawner, this)) director.Spawner = null;
        }

        private void Update()
        {
            WorldRole current = NetSession.Role;
            if (current == role)
            {
                StockTerritory();
                return;
            }
            role = current;
            Clear();
        }

        /// <summary>
        /// Sends one moth to a held territory that is short of them. In a full marsh the next plan finds one moth too many and
        /// takes away the one farthest from every player, so none is sent while that one is close enough to be seen going.
        /// </summary>
        private void StockTerritory()
        {
            if (stock == null || !stock.IsHeld || !NetSession.HasWorldAuthority || Time.time < nextStockCheck) return;
            nextStockCheck = Time.time + StockCheckSeconds;
            NpcPopulationDirective[] plan = director != null ? director.LastPlan : null;
            int target = plan != null ? plan[(int)SpeciesId.Moth].TargetTotal : 0;
            List<NpcBug> moths = live[(int)SpeciesId.Moth];
            if (!stock.WantsMoth(Time.time, CountInTerritory(moths), target)) return;
            if (CountNpcs(SpeciesId.Moth) >= target)
            {
                Farthest(moths, out float distanceSqr);
                // Where culls wait for more distance, so does the moth that would call for one.
                float clear = NetSession.IsShared ? CullDistance : SpawnSight.ClearDistance;
                if (distanceSqr < clear * clear) return;
            }
            if (TryGetHabitat(SpeciesId.Moth, out Habitat habitat) && TrySpawn(habitat, toTerritory: true)) stock.MothSent(Time.time);
        }

        public int CountNpcs(SpeciesId species)
        {
            List<NpcBug> list = live[(int)species];
            for (int i = list.Count - 1; i >= 0; i--)
            {
                if (list[i] == null) list.RemoveAt(i);
            }
            return list.Count;
        }

        public void Apply(in NpcPopulationDirective directive, LiveMarsh marsh)
        {
            if (!NetSession.HasWorldAuthority) return;
            int index = (int)directive.Species;
            if (directive.DespawnCount > 0)
            {
                // Alone there is nobody to mislead.
                bool evenInSight = !NetSession.IsShared || CullIsOverdue(index);
                for (int i = 0; i < directive.DespawnCount; i++)
                {
                    if (!RemoveFarthest(live[index], evenInSight)) return;
                }
                cullWaitingSince[index] = Time.time;
                return;
            }
            if (directive.SpawnCount <= 0) return;
            if (!TryGetHabitat(directive.Species, out Habitat habitat)) return;
            int allowed = directive.SpawnCount - CoolingDeaths(index);
            for (int i = 0; i < allowed; i++)
            {
                if (!TrySpawn(habitat)) return;
            }
        }

        /// <summary>The plan has wanted fewer of this species for too long.</summary>
        private bool CullIsOverdue(int species)
        {
            float now = Time.time;
            if (now - cullAskedAt[species] > CullForgetSeconds) cullWaitingSince[species] = now;
            cullAskedAt[species] = now;
            return now - cullWaitingSince[species] >= MaxCullWait;
        }

        /// <summary>Deaths of this species still inside their respawn cooldown; expired ones are dropped.</summary>
        private int CoolingDeaths(int species)
        {
            int kept = 0;
            float now = Time.time;
            for (int i = 0; i < pendingDeaths[species]; i++)
            {
                float readyAt = deathClocks[species, i];
                if (readyAt > now) deathClocks[species, kept++] = readyAt;
            }
            pendingDeaths[species] = kept;
            return kept;
        }

        private bool TryGetHabitat(SpeciesId species, out Habitat habitat)
        {
            for (int i = 0; i < habitats.Length; i++)
            {
                if (habitats[i].species == species && habitats[i].prefab != null && habitats[i].zone != null)
                {
                    habitat = habitats[i];
                    return true;
                }
            }
            habitat = default;
            return false;
        }

        /// <summary>False when every spot tried is in some player's view.</summary>
        private bool TrySpawn(in Habitat habitat, bool toTerritory = false)
        {
            Vector3 centre = habitat.zone.transform.position;
            Vector3 half = habitat.areaHalfSize;
            Vector3 position = centre;
            Rect bounds = layout != null
                ? MarshHotspots.NpcBounds(layout)
                : Rect.MinMaxRect(centre.x - half.x, centre.z - half.z, centre.x + half.x, centre.z + half.z);
            bool hidden = false;
            if (layout != null && layout.NpcSpawnZones.Count > 0)
            {
                hidden = PlaceInZone(habitat, toTerritory, out centre, out half, out position);
            }
            else
            {
                for (int attempt = 0; attempt < 10 && !hidden; attempt++)
                {
                    position = centre + Vector3.Scale(new Vector3(
                        UnityEngine.Random.Range(-0.9f, 0.9f), UnityEngine.Random.Range(-0.5f, 0.5f), UnityEngine.Random.Range(-0.9f, 0.9f)), half);
                    hidden = HiddenFromPlayers(position);
                }
            }
            if (!hidden) return false;

            // Networked objects must sit at the root; offline NPCs stay tidy under the spawner.
            Transform parent = role == WorldRole.Offline ? transform : null;
            NpcBug bug = Instantiate(habitat.prefab, position, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f), parent);
            bug.Begin(habitat.aiProfile, unchecked(spawned++ * 7919 + (int)habitat.species), centre, half, bounds, layout);
            bug.Removed += onRemoved;
            live[(int)habitat.species].Add(bug);
            NetSession.SpawnIfAuthority(bug.gameObject);
            return true;
        }

        /// <summary>A start in one of the generated spawn zones and its home. False when no spot tried is hidden from players (and dry and clear, for a walker).</summary>
        private bool PlaceInZone(in Habitat habitat, bool toTerritory, out Vector3 centre, out Vector3 half, out Vector3 position)
        {
            IReadOnlyList<MarshSpawnZone> zones = layout.NpcSpawnZones;
            // NPCs keep their habitat's height above the ground, wherever they appear.
            Vector3 home = habitat.zone.transform.position;
            float lift = home.y - MarshLayoutQueries.GroundAt(layout, new Vector2(home.x, home.z));
            MarshSpawnZone zone = zones[0];
            Vector2 point = zone.Center;
            bool ambusher = habitat.species == SpeciesId.PrayingMantis;
            bool nearLandmark = MarshHotspots.GoesToHotspot(UnityEngine.Random.value, ambusher ? perches.Count : hotspots.Count);
            bool hidden = false;
            for (int attempt = 0; attempt < 10 && !hidden; attempt++)
            {
                if (toTerritory)
                {
                    // It may appear outside the circle, behind a player who stands in it, but its home is the middle.
                    zone = new MarshSpawnZone(stock.Middle, 0f);
                    point = MarshHotspots.ArrivalPoint(stock.Middle, UnityEngine.Random.value, UnityEngine.Random.value);
                }
                else if (nearLandmark && ambusher)
                {
                    MarshSpawnZone perch = perches[nextPlace[(int)habitat.species]++ % perches.Count];
                    point = MarshHotspots.PointBeside(perch, UnityEngine.Random.value, UnityEngine.Random.value, layout.PlayableBounds);
                    // It waits where it is put, so its home is that spot and not the middle of the log.
                    zone = new MarshSpawnZone(point, 0f);
                }
                else if (nearLandmark)
                {
                    // The NPC roams round the hotspot itself, so the action stays where the landmarks are.
                    Vector2 spot = hotspots[nextPlace[(int)habitat.species]++ % hotspots.Count];
                    zone = new MarshSpawnZone(spot, MarshHotspots.SpawnRadius);
                    point = MarshHotspots.PointNear(spot, UnityEngine.Random.value, UnityEngine.Random.value, layout.PlayableBounds);
                }
                else
                {
                    zone = zones[UnityEngine.Random.Range(0, zones.Count)];
                    point = MarshLayoutQueries.PointInZone(zone, UnityEngine.Random.value, UnityEngine.Random.value);
                }
                var candidate = new Vector3(point.x, FloorAt(habitat, point) + lift, point.y);
                bool standable = habitat.prefab.Flies ||
                    (MarshLayoutQueries.NearestShoreDistance(layout, point) > 0f && !MarshHotspots.InsideObstacle(layout, point));
                hidden = standable && HiddenFromPlayers(candidate);
            }
            // The habitat's own box can span the marsh, and fitting that inside would drag every home to the middle.
            var roamHalf = new Vector3(MarshHotspots.NpcHomeInset, habitat.areaHalfSize.y, MarshHotspots.NpcHomeInset);
            MarshLayoutQueries.NpcArea(zone, roamHalf, layout.PlayableBounds, out Vector2 areaCentre, out half);
            float ground = FloorAt(habitat, areaCentre);
            centre = new Vector3(areaCentre.x, ground + lift, areaCentre.y);
            float y = FloorAt(habitat, point) + lift + UnityEngine.Random.Range(-0.5f, 0.5f) * half.y;
            position = new Vector3(point.x, y, point.y);
            return hidden;
        }

        // A flyer keeps its height over a pond's water; a walker's is measured from the bed (NpcAiDriver adds the water).
        private float FloorAt(in Habitat habitat, Vector2 point) => habitat.prefab.Flies
            ? MarshLayoutQueries.SurfaceAt(layout, point)
            : MarshLayoutQueries.GroundAt(layout, point);

        private int CountInTerritory(List<NpcBug> list)
        {
            int count = 0;
            for (int i = 0; i < list.Count; i++)
            {
                NpcAiBrain brain = list[i] != null ? list[i].Driver.Brain : null;
                if (brain != null && MarshHotspots.LivesInTerritory(new Vector2(brain.Home.X, brain.Home.Z), stock.Middle)) count++;
            }
            return count;
        }

        private bool HiddenFromPlayers(Vector3 position)
        {
            var bugs = MarshBugs.All;
            for (int i = 0; i < bugs.Count; i++)
            {
                if (bugs[i].IsPlayerControlled &&
                    !SpawnSight.IsHidden(position, bugs[i].Body.position, bugs[i].Body.forward, minDistanceFromPlayers)) return false;
            }
            return true;
        }

        /// <summary>
        /// The plan wants fewer: take away the one farthest from every player, where nobody sees it go. False when even that
        /// one is too close to a player, unless <paramref name="evenInSight"/>.
        /// </summary>
        private bool RemoveFarthest(List<NpcBug> list, bool evenInSight)
        {
            NpcBug farthest = Farthest(list, out float distanceSqr);
            if (farthest == null || (!evenInSight && distanceSqr < CullDistance * CullDistance)) return false;
            list.Remove(farthest);
            farthest.Removed -= onRemoved; // culled, not killed: no respawn cooldown
            farthest.Remove();
            return true;
        }

        /// <summary>The one farthest from every player, or null, and its squared distance to the nearest of them (-1 for null).</summary>
        private static NpcBug Farthest(List<NpcBug> list, out float best)
        {
            NpcBug farthest = null;
            best = -1f;
            NetworkManager manager = NetSession.IsShared && NetSession.HasWorldAuthority ? NetworkManager.Singleton : null;
            for (int i = 0; i < list.Count; i++)
            {
                NpcBug bug = list[i];
                if (bug == null) continue;
                float nearest = float.MaxValue;
                var bugs = MarshBugs.All;
                for (int j = 0; j < bugs.Count; j++)
                {
                    if (!bugs[j].IsPlayerControlled) continue;
                    nearest = Mathf.Min(nearest, (bugs[j].Body.position - bug.transform.position).sqrMagnitude);
                }
                // Juveniles watch too, but MarshBugs lists only adults.
                for (int j = 0; manager != null && j < manager.ConnectedClientsList.Count; j++)
                {
                    NetworkObject player = manager.ConnectedClientsList[j].PlayerObject;
                    if (player != null) nearest = Mathf.Min(nearest, (player.transform.position - bug.transform.position).sqrMagnitude);
                }
                if (nearest > best)
                {
                    best = nearest;
                    farthest = bug;
                }
            }
            return farthest;
        }

        private void OnRemoved(NpcBug bug)
        {
            bug.Removed -= onRemoved;
            int index = (int)bug.Species;
            live[index].Remove(bug);
            if (pendingDeaths[index] < MaxPendingDeaths)
                deathClocks[index, pendingDeaths[index]++] = Time.time + NpcSpeciesProfile.Get(bug.Species).RespawnCooldown;
        }

        private void Clear()
        {
            for (int s = 0; s < live.Length; s++)
            {
                List<NpcBug> list = live[s];
                for (int i = 0; i < list.Count; i++)
                {
                    if (list[i] == null) continue;
                    list[i].Removed -= onRemoved;
                    list[i].Remove();
                }
                list.Clear();
                pendingDeaths[s] = 0;
            }
        }
    }
}
