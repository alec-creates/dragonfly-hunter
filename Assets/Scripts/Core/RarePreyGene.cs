using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Marks a prey or fly prefab as rare: put it next to <c>Prey</c> or <c>FlyPrey</c>. Rare prey is high-value food: it
    /// feeds like <see cref="RareCatchBonus.Meals"/> ordinary catches, and an adult grows by
    /// <see cref="GrowthLifecycle.RareCatchBonusPoints"/> more. The catch also pays <see cref="BonusEp"/> and is called out
    /// on screen (<see cref="GameSession.RareCaught"/>). It teaches no gene and drops nothing; the class keeps its old name because
    /// the prefabs refer to it.
    /// </summary>
    [DisallowMultipleComponent]
    public class RarePreyGene : MonoBehaviour
    {
        [Tooltip("Name in the rare catch callout, such as Armored Beetle Larva.")]
        [SerializeField] private string speciesName;
        [Tooltip("Flat EP added to every catch of this prey.")]
        [SerializeField] private int discoveryBonusEp = 8;

        private bool consumed;

        public string SpeciesName => string.IsNullOrWhiteSpace(speciesName) ? "Rare prey" : speciesName.Trim();
        public int BonusEp => Mathf.Max(0, discoveryBonusEp);

        /// <summary>
        /// The local player caught this prey: grants <see cref="BonusEp"/> and raises the callout. Returns the EP awarded.
        /// A second call on the same instance awards nothing.
        /// </summary>
        public int NotifyCaught()
        {
            bool firstCatch = !consumed;
            RunState run = RunState.Instance;
            bool alive = run != null && !run.IsDead;
            int bonus = RareCatchBonus.Claim(ref consumed, alive, BonusEp);
            if (!firstCatch || !alive) return 0;
            run.AddEvolutionPoints(bonus);
            run.RaiseFeedback(ThreatBeat.RareCatch);
            if (GameSession.Exists) GameSession.Instance.RaiseRareCaught(SpeciesName);
            return bonus;
        }
    }
}
