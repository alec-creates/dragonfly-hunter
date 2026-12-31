using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Marks a prey or fly prefab as rare: put it next to <c>Prey</c> or <c>FlyPrey</c>. Rare prey is high-value food: it
    /// feeds like <see cref="RareCatchBonus.Meals"/> ordinary catches, and an adult grows by
    /// <see cref="GrowthLifecycle.RareCatchBonusPoints"/> more. The catch is also called out
    /// on screen (<see cref="GameSession.RareCaught"/>). It teaches no gene and drops nothing; the class keeps its old name because
    /// the prefabs refer to it.
    /// </summary>
    [DisallowMultipleComponent]
    public class RarePreyGene : MonoBehaviour
    {
        [Tooltip("Name in the rare catch callout, such as Armored Beetle Larva.")]
        [SerializeField] private string speciesName;

        private bool consumed;

        public string SpeciesName => string.IsNullOrWhiteSpace(speciesName) ? "Rare prey" : speciesName.Trim();

        /// <summary>
        /// The local player caught this prey: raises the callout. A second call on the same instance does nothing.
        /// </summary>
        public void NotifyCaught()
        {
            RunState run = RunState.Instance;
            if (!RareCatchBonus.Claim(ref consumed, run != null && !run.IsDead)) return;
            run.RaiseFeedback(ThreatBeat.RareCatch);
            if (GameSession.Exists) GameSession.Instance.RaiseRareCaught(SpeciesName);
        }
    }
}
