using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Put this on a prey or fly prefab, next to <c>Prey</c> or <c>FlyPrey</c>.
    /// Their catch methods call <see cref="NotifyCaught"/>. In a marsh with extraction zones
    /// (<see cref="GameSession.CarriesGeneSamples"/>) the gene becomes a <see cref="GeneSample"/> carried in the
    /// abdomen (<see cref="RunState.Abdomen"/>), banked only by extracting; a full abdomen drops it as a Gene Pod.
    /// Anywhere else (the nymph sandbox) the catch unlocks the gene at once, grants bonus EP, and raises
    /// <see cref="GameSession.OnGeneDiscovered"/>.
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
        /// Carries the gene as a sample (extraction marsh) or unlocks it the first time, grants <see cref="DiscoveryBonusEp"/>,
        /// and raises the discovery event. Returns the EP awarded now: 0 for a carried sample, whose EP waits for the bank.
        /// A second call on the same instance awards nothing.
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

            RunState run = RunState.Instance;
            if (GameSession.Instance.CarriesGeneSamples && run != null)
            {
                if (run.IsDead) return 0;
                if (GeneSample.TryCreate(id, speciesName, discoveryBonusEp, out GeneSample sample)) run.Abdomen.Collect(sample);
                run.RaiseFeedback(ThreatBeat.RareCatch);
                return 0;
            }

            bool first = GameSession.Instance.UnlockGene(id);
            int bonus = discoveryBonusEp > 0 ? discoveryBonusEp : 0;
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
