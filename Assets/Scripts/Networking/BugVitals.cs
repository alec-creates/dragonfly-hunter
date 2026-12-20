using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// One bug's <see cref="BugCombatant"/> for one life, kept where the world is decided. Hatched when the bug
    /// first comes into play (so a molt fade or a perk card does not eat the spawn protection), ticked every frame
    /// with what the bug is doing, and replaced by <see cref="MarshStrikes"/> when a bite resolves.
    /// </summary>
    public sealed class BugVitals
    {
        public BugCombatant State { get; private set; }
        public bool Hatched { get; private set; }

        public float Vitality => Hatched ? State.Vitality : 0f;
        public bool IsAlive => Hatched && State.IsAlive;

        public float MaxVitality =>
            Hatched && PvpStrikeRules.TryGetMaxVitality(MarshStrikes.Combat, State.Species, State.Stage, out float max) ? max * vitalityScale : 0f;

        private float vitalityScale = 1f;

        /// <summary>
        /// A new life at full vitality. <paramref name="vitalityScale"/> is the life's <see cref="HatchQuirk.VitalityScale"/>:
        /// it scales both the vitality it hatches with and its maximum.
        /// </summary>
        public void Hatch(int id, int lineageId, SpeciesId species, LifeStageId stage, bool isPlayer, float vitalityScale = 1f)
        {
            State = BugCombatant.Hatch(id < 0 ? 0 : id, lineageId < 0 ? 0 : lineageId, species, stage, isPlayer, MarshStrikes.Combat);
            this.vitalityScale = vitalityScale > 0f && !float.IsInfinity(vitalityScale) ? vitalityScale : 1f;
            if (!Mathf.Approximately(this.vitalityScale, 1f)) State = State.WithVitality(State.Vitality * this.vitalityScale);
            Hatched = true;
        }

        public void Clear() => Hatched = false;

        public void Set(in BugCombatant state)
        {
            if (Hatched) State = state;
        }

        /// <summary>Copies in what the bug is doing this frame, then advances its timers.</summary>
        public void Tick(float deltaTime, bool fleeing, bool absorbsIncoming)
        {
            if (!Hatched) return;
            State = State.WithFleeing(fleeing).WithAbsorbsIncoming(absorbsIncoming).Tick(deltaTime, MarshStrikes.Combat);
        }

        /// <summary>Starts the species' dodge window if it has one, it is idle, and stamina covers it.</summary>
        public bool TryDodge()
        {
            if (!Hatched || !State.TryDodge(MarshStrikes.Combat, out BugCombatant dodged)) return false;
            State = dodged;
            return true;
        }
    }
}
