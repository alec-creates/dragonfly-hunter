using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Put this on a prey or fly prefab, next to <c>Prey</c> or <c>FlyPrey</c>.
    /// Their catch methods call <see cref="NotifyCaught"/>, which unlocks the gene once,
    /// grants bonus EP on every catch, and raises <see cref="GameSession.OnGeneDiscovered"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public class RarePreyGene : MonoBehaviour
    {
        [Tooltip("EvolutionCatalog id, such as chitin_plating. Must be a mutation with RequiresUnlock.")]
        [SerializeField] private string mutationId;
        [Tooltip("Toast name, such as Armored Beetle Larva. Leave empty to use the catalog species.")]
        [SerializeField] private string speciesName;
        [Tooltip("Flat EP added on every catch of this prey, including the first discovery.")]
        [SerializeField] private int discoveryBonusEp = 8;

        private bool consumed;

        public string MutationId => mutationId;
        public string SpeciesName => speciesName;
        public int DiscoveryBonusEp => discoveryBonusEp;

        /// <summary>
        /// Unlocks the gene the first time, grants <see cref="DiscoveryBonusEp"/>, and raises the discovery event.
        /// Returns the EP awarded. A second call on the same instance awards nothing.
        /// </summary>
        public int NotifyCaught()
        {
            if (consumed) return 0;
            consumed = true;

            if (!GameSession.Exists) return 0;

            string id = string.IsNullOrEmpty(mutationId) ? "" : mutationId.Trim();
            MutationDefinition mutation = EvolutionCatalog.GetMutation(id);
            if (mutation == null || !mutation.RequiresUnlock)
            {
                Debug.LogWarning($"Dragonfly Hunter: RarePreyGene on '{name}' does not match an unlockable gene ('{mutationId}').");
                return 0;
            }

            bool first = GameSession.Instance.UnlockGene(id);
            int bonus = discoveryBonusEp > 0 ? discoveryBonusEp : 0;
            RunState run = RunState.Instance;
            if (bonus > 0 && run != null && !run.IsDead)
                run.AddEvolutionPoints(bonus);
            else
                bonus = 0;

            if (run != null)
                run.RaiseFeedback(first ? ThreatBeat.GeneDiscovered : ThreatBeat.RareCatch);

            string species = string.IsNullOrEmpty(speciesName) ? "" : speciesName.Trim();
            if (string.IsNullOrEmpty(species)) species = mutation.SourceSpecies;
            if (string.IsNullOrEmpty(species)) species = mutation.Name;

            GameSession.Instance.RaiseGeneDiscovered(new GeneDiscovery(mutation.Id, mutation.Name, species, bonus, first));
            return bonus;
        }
    }
}
