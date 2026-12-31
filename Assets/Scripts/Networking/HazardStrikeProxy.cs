using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// A hazard plant standing in as the "attacker" of a hit, so plant damage runs through the marsh's own
    /// host-authoritative wound path (<see cref="MarshStrikes.DashCut"/>): the victim's vitality is updated and synced,
    /// its owner hears it was hurt, and <see cref="HitFeedback"/> plays the hit for everyone. Like a dash cut, a plant
    /// wounds but never kills. It belongs to no family and to no player, is never in <see cref="MarshBugs"/>, and nothing
    /// can bite it back. Moved next to each victim just before the hit, so the hit reads as coming from the plant.
    /// </summary>
    public sealed class HazardStrikeProxy : MonoBehaviour, IMarshBug, ICombatBug
    {
        /// <summary>How far from the victim, toward the plant, the hit comes from.</summary>
        private const float Offset = 0.5f;

        private readonly BugVitals vitals = new BugVitals();

        public Transform Body => transform;
        // A moth's identity: no NPC holds a grudge against a moth that "bit" it (only dragonflies do).
        public SpeciesId Species => SpeciesId.Moth;
        public bool IsPlayerControlled => false;
        public int LineageId => 0;
        public bool IsHuntable => false;
        public Vector3 Velocity => Vector3.zero;
        public bool StunsPredators => false;
        public PartBuild Build => null;
        public IMarshBug Bug => this;
        public BugVitals Vitals => vitals;
        public bool IsDashing => false;

        private void Awake() => vitals.Hatch(MarshStrikes.IdOf(transform), 0, SpeciesId.Moth, LifeStageId.Adult, false);

        /// <summary>
        /// Wounds <paramref name="victim"/> by <paramref name="damage"/> from a plant at <paramref name="plant"/>. Returns the
        /// vitality actually taken (0 if nothing landed: out of play, freshly spawned, or already at 1).
        /// </summary>
        public float Hurt(ICombatBug victim, Vector3 plant, float damage)
        {
            if (victim == null || victim.Bug?.Body == null || damage <= 0f) return 0f;
            if (!vitals.Hatched) vitals.Hatch(MarshStrikes.IdOf(transform), 0, SpeciesId.Moth, LifeStageId.Adult, false);
            Vector3 at = victim.Bug.Body.position;
            Vector3 toPlant = new Vector3(plant.x - at.x, 0f, plant.z - at.z);
            transform.position = at + (toPlant.sqrMagnitude > 0.0001f ? toPlant.normalized : Vector3.down) * Offset;
            BugStrikeResult result = MarshStrikes.DashCut(this, victim, damage / MarshStrikes.DashCutDamage);
            return result.Landed ? result.Damage : 0f;
        }

        public void OnStruck(in BugStrikeResult result, ICombatBug attacker)
        {
        }

        public void OnBiteResolved(in BugStrikeResult result, ICombatBug target)
        {
        }
    }
}
