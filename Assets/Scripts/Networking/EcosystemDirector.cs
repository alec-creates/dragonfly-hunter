using DragonflyHunter.Core;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// What the NPC step plugs in: spawns and removes NPC bugs of one species when the ecosystem plan asks.
    /// The live marsh gives it the habitat zones to place them in.
    /// </summary>
    public interface INpcSpawner
    {
        /// <summary>NPC bugs of this species in the marsh right now.</summary>
        int CountNpcs(SpeciesId species);

        /// <summary>Spawn <see cref="NpcPopulationDirective.SpawnCount"/> or remove <see cref="NpcPopulationDirective.DespawnCount"/> NPCs.</summary>
        void Apply(in NpcPopulationDirective directive, LiveMarsh marsh);
    }

    /// <summary>
    /// Runs <see cref="MarshEcosystemPlanner"/> every couple of seconds wherever the marsh's creatures are decided:
    /// offline, or on the host of an online marsh (never on a client). It counts players per species, asks the
    /// planner how many NPC bugs each species should have, and hands the result to <see cref="Spawner"/>.
    /// No NPCs exist yet, so <see cref="Spawner"/> is empty and the plan is only kept in <see cref="LastPlan"/>
    /// to read in the Inspector's debug view; the NPC step assigns a spawner here and nothing else changes.
    /// </summary>
    public class EcosystemDirector : MonoBehaviour
    {
        [SerializeField] private LiveMarsh liveMarsh;
        [Tooltip("Seconds between ecosystem plans.")]
        [SerializeField] private float planInterval = 2f;

        private readonly MarshEcosystemPlanner planner = new MarshEcosystemPlanner(MarshEcosystemConfig.CreateDefault());
        private int[] players;
        private int[] npcs;
        private NpcPopulationDirective[] plan;
        private float nextPlan;

        /// <summary>The NPC spawner, assigned by the NPC step. Null: plan only.</summary>
        public INpcSpawner Spawner { get; set; }

        /// <summary>The most recent plan, one entry per <see cref="SpeciesId"/>.</summary>
        public NpcPopulationDirective[] LastPlan => plan;

        private void Awake()
        {
            players = new int[SpeciesCatalog.Count];
            npcs = new int[SpeciesCatalog.Count];
            plan = new NpcPopulationDirective[SpeciesCatalog.Count];
        }

        private void Update()
        {
            if (!NetSession.HasWorldAuthority || Time.unscaledTime < nextPlan) return;
            nextPlan = Time.unscaledTime + planInterval;

            CountPlayers();
            for (int i = 0; i < npcs.Length; i++) npcs[i] = Spawner != null ? Spawner.CountNpcs((SpeciesId)i) : 0;
            planner.Plan(players, npcs, plan);

            if (Spawner == null) return;
            for (int i = 0; i < plan.Length; i++)
            {
                if (plan[i].SpawnCount > 0 || plan[i].DespawnCount > 0) Spawner.Apply(plan[i], liveMarsh);
            }
        }

        /// <summary>
        /// Offline: this player, as the lineage's species. Online: every player adult by its species, and every
        /// connected player without one (still a juvenile in their own pond) as their lineage's likely species,
        /// the dragonfly, until juveniles are shared too.
        /// </summary>
        private void CountPlayers()
        {
            for (int i = 0; i < players.Length; i++) players[i] = 0;

            NetworkManager manager = NetworkManager.Singleton;
            if (!NetSession.IsActive || manager == null)
            {
                SpeciesId species = GameSession.Exists ? GameSession.Instance.Lineage.SpeciesId : SpeciesId.Dragonfly;
                players[(int)species] = 1;
                return;
            }

            int withBodies = 0;
            var bugs = MarshBugs.All;
            for (int i = 0; i < bugs.Count; i++)
            {
                if (!bugs[i].IsPlayerControlled) continue;
                players[(int)bugs[i].Species]++;
                withBodies++;
            }
            int juveniles = manager.ConnectedClientsIds.Count - withBodies;
            if (juveniles > 0) players[(int)SpeciesId.Dragonfly] += juveniles;
        }
    }
}
