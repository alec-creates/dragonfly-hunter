using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Who a hazard plant affects and how: plain rules shared by the host's hazard loop, NPC senses and tests.
    /// Effects come only from the plant's <see cref="HazardPlantTuning"/> masks; no part or ability makes a bug immune
    /// (Razor Wings dash through a thornbush like anything else).
    /// </summary>
    public static class HazardRules
    {
        /// <summary>How far below a plant's base a bug still counts as inside it (bugs hug uneven ground).</summary>
        public const float BelowBase = 0.5f;

        public static HazardTargets TargetOf(SpeciesId species)
        {
            switch (species)
            {
                case SpeciesId.Moth: return HazardTargets.Moth;
                case SpeciesId.PrayingMantis: return HazardTargets.Mantis;
                default: return HazardTargets.Dragonfly;
            }
        }

        public static bool Affects(HazardTargets mask, HazardTargets who) => who != HazardTargets.None && (mask & who) == who;

        /// <summary>True when <paramref name="bug"/> is inside the plant's upright cylinder at <paramref name="plant"/>.</summary>
        public static bool Inside(HazardPlantTuning tuning, Vector3 plant, Vector3 bug)
        {
            float dx = bug.x - plant.x;
            float dz = bug.z - plant.z;
            if (dx * dx + dz * dz > tuning.Radius * tuning.Radius) return false;
            return bug.y >= plant.y - BelowBase && bug.y <= plant.y + tuning.Height;
        }

        /// <summary>What touching the plant does to <paramref name="who"/>, ignoring timing (cooldowns, the snap cycle).</summary>
        public static HazardContact Touch(HazardPlantTuning tuning, HazardTargets who)
        {
            float damage = Affects(tuning.DamageTargets, who) ? tuning.Damage : 0f;
            bool holds = Affects(tuning.HoldTargets, who);
            float hold = holds ? tuning.HoldSeconds : 0f;
            // A held bug is slowed after it pulls free, even if the plant does not otherwise slow its kind.
            bool slows = holds || Affects(tuning.SlowTargets, who);
            float slow = slows ? tuning.SlowSeconds : 0f;
            return new HazardContact(damage, hold, slow, tuning.SlowScale, tuning.RegrabSeconds);
        }

        /// <summary>True when a bug of this kind sets a snapping plant off (it is one the snap would hurt).</summary>
        public static bool SetsOff(HazardPlantTuning tuning, HazardTargets who) =>
            tuning.Trigger == HazardTrigger.Snap && Affects(tuning.DamageTargets, who);

        /// <summary>True when the plant hides a bug of this kind from predators while it is inside.</summary>
        public static bool Conceals(HazardPlantTuning tuning, HazardTargets who) => Affects(tuning.ConcealTargets, who);

        /// <summary>The vitality a bug keeps after a hazard hit: hazards wound but never kill, and leave at least 1.</summary>
        public static float VitalityAfter(float vitality, float damage)
        {
            if (vitality <= 1f || damage <= 0f) return vitality;
            float left = vitality - damage;
            return left < 1f ? 1f : left;
        }
    }
}
