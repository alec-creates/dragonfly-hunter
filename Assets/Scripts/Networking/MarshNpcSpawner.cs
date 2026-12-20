using System;
using System.Collections.Generic;
using DragonflyHunter.Core;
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
    /// zone, starts at its habitat's height above the ground there, and roams a box of its habitat's size centred on
    /// that zone and kept inside the glass (<see cref="MarshLayoutQueries.NpcArea"/>). The box's centre is the home its
    /// <see cref="NpcAiDriver"/> hands the <see cref="NpcAiBrain"/>, so each NPC patrols and holds territory in its zone.
    /// Most of them (<see cref="MarshHotspots.SpawnShare"/>) appear round the marsh's hotspots instead (pond banks, the big
    /// logs and rocks) and patrol there, so an adult flying between landmarks keeps running into prey and threats.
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
        private WorldRole role;
        private int spawned;

        /// <summary>
        /// NPCs now appear in <paramref name="generated"/>'s spawn zones (null goes back to the habitat boxes). Any NPCs
        /// already out are cleared, and the next plan refills the marsh.
        /// </summary>
        public void UseSpawnZones(MarshLayout generated)
        {
            layout = generated;
            MarshHotspots.Collect(layout, hotspots);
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
            if (current == role) return;
            role = current;
            Clear();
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
                for (int i = 0; i < directive.DespawnCount; i++) RemoveFarthest(live[index]);
                return;
            }
            if (directive.SpawnCount <= 0) return;
            if (!TryGetHabitat(directive.Species, out Habitat habitat)) return;
            int allowed = directive.SpawnCount - CoolingDeaths(index);
            for (int i = 0; i < allowed; i++) Spawn(habitat);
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

        private void Spawn(in Habitat habitat)
        {
            Vector3 centre = habitat.zone.transform.position;
            Vector3 half = habitat.areaHalfSize;
            Vector3 position = centre;
            if (layout != null && layout.NpcSpawnZones.Count > 0)
            {
                PlaceInZone(habitat, out centre, out half, out position);
            }
            else
            {
                for (int attempt = 0; attempt < 10; attempt++)
                {
                    position = centre + Vector3.Scale(new Vector3(
                        UnityEngine.Random.Range(-0.9f, 0.9f), UnityEngine.Random.Range(-0.5f, 0.5f), UnityEngine.Random.Range(-0.9f, 0.9f)), half);
                    if (FarFromPlayers(position)) break;
                }
            }

            // Networked objects must sit at the root; offline NPCs stay tidy under the spawner.
            Transform parent = role == WorldRole.Offline ? transform : null;
            NpcBug bug = Instantiate(habitat.prefab, position, Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f), parent);
            bug.Begin(habitat.aiProfile, unchecked(spawned++ * 7919 + (int)habitat.species), centre, half);
            bug.Removed += onRemoved;
            live[(int)habitat.species].Add(bug);
            NetSession.SpawnIfAuthority(bug.gameObject);
        }

        /// <summary>A start in one of the generated spawn zones, away from players when it can be, and the box to roam.</summary>
        private void PlaceInZone(in Habitat habitat, out Vector3 centre, out Vector3 half, out Vector3 position)
        {
            IReadOnlyList<MarshSpawnZone> zones = layout.NpcSpawnZones;
            // NPCs keep their habitat's height above the ground, wherever they appear.
            Vector3 home = habitat.zone.transform.position;
            float lift = home.y - MarshLayoutQueries.GroundAt(layout, new Vector2(home.x, home.z));
            MarshSpawnZone zone = zones[0];
            Vector2 point = zone.Center;
            bool nearHotspot = MarshHotspots.GoesToHotspot(UnityEngine.Random.value, hotspots.Count);
            for (int attempt = 0; attempt < 10; attempt++)
            {
                if (nearHotspot)
                {
                    // The NPC roams round the hotspot itself, so the action stays where the landmarks are.
                    Vector2 spot = hotspots[MarshHotspots.Pick(UnityEngine.Random.value, hotspots.Count)];
                    zone = new MarshSpawnZone(spot, MarshHotspots.SpawnRadius);
                    point = MarshHotspots.PointNear(spot, UnityEngine.Random.value, UnityEngine.Random.value, layout.PlayableBounds);
                }
                else
                {
                    zone = zones[UnityEngine.Random.Range(0, zones.Count)];
                    point = MarshLayoutQueries.PointInZone(zone, UnityEngine.Random.value, UnityEngine.Random.value);
                }
                var candidate = new Vector3(point.x, MarshLayoutQueries.GroundAt(layout, point) + lift, point.y);
                if (FarFromPlayers(candidate)) break;
            }
            MarshLayoutQueries.NpcArea(zone, habitat.areaHalfSize, layout.PlayableBounds, out Vector2 areaCentre, out half);
            float ground = MarshLayoutQueries.GroundAt(layout, areaCentre);
            centre = new Vector3(areaCentre.x, ground + lift, areaCentre.y);
            float y = MarshLayoutQueries.GroundAt(layout, point) + lift + UnityEngine.Random.Range(-0.5f, 0.5f) * half.y;
            position = new Vector3(point.x, y, point.y);
        }

        private bool FarFromPlayers(Vector3 position)
        {
            float min = minDistanceFromPlayers * minDistanceFromPlayers;
            var bugs = MarshBugs.All;
            for (int i = 0; i < bugs.Count; i++)
            {
                if (bugs[i].IsPlayerControlled && (bugs[i].Body.position - position).sqrMagnitude < min) return false;
            }
            return true;
        }

        /// <summary>The plan wants fewer: take away the one farthest from every player, where nobody sees it go.</summary>
        private void RemoveFarthest(List<NpcBug> list)
        {
            NpcBug farthest = null;
            float best = -1f;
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
                if (nearest > best)
                {
                    best = nearest;
                    farthest = bug;
                }
            }
            if (farthest == null) return;
            list.Remove(farthest);
            farthest.Removed -= onRemoved; // culled, not killed: no respawn cooldown
            farthest.Remove();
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
