using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Whether an NPC may open a cannibal hunt on a bug of its own species, with the gates <see cref="PvpStrikeRules"/>
    /// uses: the species must allow cannibalism, both bugs must be hatched adults out of spawn protection, and a rival at
    /// a later stage is never taken. A clearly weaker rival (earlier stage or a smaller instar while not larger, a much
    /// smaller body, or low vitality) is always worth it. A merely not-larger rival is worth it only by hunger:
    /// <see cref="Willingness"/> is then hunger times <see cref="HungerWeight"/>, and the brain compares it with a roll.
    /// Lineage and self checks stay in the brain, which skips allies before asking.
    /// </summary>
    public sealed class NpcRivalRules
    {
        /// <summary>Same-stage rival must be this many instars smaller to count as clearly weaker.</summary>
        public const int MinInstarAdvantage = 1;
        /// <summary>Rival size power divided by ours. At or below this, the rival is clearly smaller.</summary>
        public const float MaxSizeRatio = 0.8f;
        /// <summary>Vitality over the stage maximum. At or below this, a rival who is not larger is hurt enough to hunt.</summary>
        public const float WeakVitalityFraction = 0.45f;
        /// <summary>How far an empty stomach pushes a borderline, not-larger rival.</summary>
        public const float HungerWeight = 0.7f;
        /// <summary>Hunger never considers a rival whose size ratio is above this. 1 means "not larger than us".</summary>
        public const float HungerSizeRatio = 1f;

        private readonly SpeciesId species;
        private readonly SpeciesCombatTuning combat;
        private readonly float instarPower;

        /// <summary>Null <paramref name="combatConfig"/> uses <see cref="SpeciesCombatTuning.CreateDefault"/>.</summary>
        public NpcRivalRules(SpeciesId species, PvpCombatConfig combatConfig)
        {
            this.species = species;
            if (combatConfig == null)
            {
                combat = SpeciesCombatTuning.CreateDefault(species);
                instarPower = PvpCombatConfig.DefaultInstarPower;
                return;
            }

            if (!combatConfig.TryGetTuning(species, out combat))
                throw new ArgumentException("Combat config has no row for " + species + ".", nameof(combatConfig));
            instarPower = combatConfig.InstarPower;
        }

        public SpeciesId Species => species;
        public bool AllowsCannibalism => combat.AllowsCannibalism;

        /// <summary>
        /// 0 when <paramref name="rival"/> is off limits, 1 when it is clearly weaker, otherwise hunger times
        /// <see cref="HungerWeight"/> for a not-larger rival. <paramref name="hunger"/> is 0 full to 1 starving.
        /// </summary>
        public float Willingness(in NpcAiCombat self, in NpcAiCombat rival, float hunger, out bool clearlyWeaker)
        {
            clearlyWeaker = false;
            if (!combat.AllowsCannibalism || !self.IsKnown || !rival.IsKnown) return 0f;
            if (self.Stage != LifeStageId.Adult || self.Instar < 0 || rival.Instar < 0) return 0f;
            if (IsProtected(self.SpawnProtectionRemaining) || IsProtected(rival.SpawnProtectionRemaining)) return 0f;
            if (!TryVitalityFraction(rival, out float vitalityFraction)) return 0f;

            int selfStage = StageIndex(self.Stage);
            int rivalStage = StageIndex(rival.Stage);
            if (selfStage < 0 || rivalStage < 0 || rivalStage > selfStage) return 0f;

            float selfPower = SizePower(self.Stage, self.Instar);
            float rivalPower = SizePower(rival.Stage, rival.Instar);
            if (!(selfPower > 0f) || !(rivalPower > 0f)) return 0f;
            float sizeRatio = rivalPower / selfPower;

            bool lowerInstar = rival.Instar <= self.Instar - MinInstarAdvantage;
            bool earlierStage = rivalStage < selfStage;
            bool notLarger = sizeRatio <= 1f;
            clearlyWeaker = ((earlierStage || lowerInstar) && notLarger)
                || sizeRatio <= MaxSizeRatio
                || (vitalityFraction <= WeakVitalityFraction && rival.Instar <= self.Instar);
            if (clearlyWeaker) return 1f;

            if (sizeRatio > HungerSizeRatio || rival.Instar > self.Instar) return 0f;
            return NpcAiMath.Clamp01(hunger) * HungerWeight;
        }

        private static bool IsProtected(float remaining)
        {
            // A broken timer reads as protected, so bad data never opens a fight.
            if (float.IsNaN(remaining) || float.IsInfinity(remaining)) return true;
            return remaining > 0f;
        }

        private bool TryVitalityFraction(in NpcAiCombat rival, out float fraction)
        {
            fraction = 0f;
            if (!NpcAiMath.IsFinite(rival.Vitality) || !(rival.Vitality > 0f)) return false;
            if (!combat.TryGetStage(rival.Stage, out StageCombatTuning row) || !(row.MaxVitality > 0f)) return false;
            fraction = rival.Vitality / row.MaxVitality;
            if (fraction > 1f) fraction = 1f;
            return true;
        }

        private float SizePower(LifeStageId stage, int instar)
        {
            if (instar < 0 || !combat.TryGetStage(stage, out StageCombatTuning row)) return 0f;
            float power = row.SizePower + instar * instarPower;
            return NpcAiMath.IsFinite(power) && power > 0f ? power : 0f;
        }

        private int StageIndex(LifeStageId stage)
        {
            SpeciesDefinition definition = SpeciesCatalog.Get(species);
            if (definition == null || definition.LifeStages == null) return -1;
            for (int i = 0; i < definition.LifeStages.Length; i++)
                if (definition.LifeStages[i] == stage) return i;
            return -1;
        }
    }
}
