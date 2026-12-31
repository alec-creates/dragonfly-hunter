using System;
using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// What the player's bloodline has earned across every lineage: the morphs unlocked and worn, the instinct picked, and
    /// how many lives finished as an Apex Elder. Dying never takes any of it away and never adds to it.
    /// Saved by <see cref="BloodlineStore"/>.
    /// </summary>
    public sealed class BloodlineProgress
    {
        private readonly BloodlineData data = new BloodlineData();

        public BloodlineProgress() : this(null) { }

        /// <summary>Takes over <paramref name="loaded"/>, dropping anything it should not hold (unknown or repeated ids, locked picks).</summary>
        public BloodlineProgress(BloodlineData loaded)
        {
            if (loaded == null) return;
            data.BloodlineCount = Math.Max(0, loaded.BloodlineCount);
            if (loaded.UnlockedMorphs != null)
                foreach (string id in loaded.UnlockedMorphs)
                    if (MorphCatalog.Get(id) != null && !data.UnlockedMorphs.Contains(id)) data.UnlockedMorphs.Add(id);
            if (!string.IsNullOrEmpty(loaded.LastUnlocked) && data.UnlockedMorphs.Contains(loaded.LastUnlocked))
                data.LastUnlocked = loaded.LastUnlocked;
            if (loaded.WornMorphs != null)
                foreach (string id in loaded.WornMorphs)
                {
                    MorphDefinition morph = MorphCatalog.Get(id);
                    if (morph != null) TryWear(morph.Species, id);
                }
            if (Enum.TryParse(loaded.Instinct, out InstinctId instinct) && Enum.IsDefined(typeof(InstinctId), instinct))
                TryPickInstinct(instinct);
        }

        /// <summary>What to save. Do not change it.</summary>
        public BloodlineData Data => data;

        public int BloodlineCount => data.BloodlineCount;

        /// <summary>
        /// The morph the latest completed life unlocked, or null when it had none left to unlock. Saved, so a recap reopened
        /// after quitting still names it.
        /// </summary>
        public MorphDefinition LastUnlocked => MorphCatalog.Get(data.LastUnlocked);

        /// <summary>Instincts open with the first morph of any species.</summary>
        public bool InstinctsUnlocked => data.UnlockedMorphs.Count > 0;

        public InstinctId ActiveInstinct { get; private set; }

        /// <summary>The default look is always unlocked.</summary>
        public bool IsUnlocked(string morphId) => string.IsNullOrEmpty(morphId) || data.UnlockedMorphs.Contains(morphId);

        /// <summary>The morph <paramref name="species"/> unlocks next, or null when it has them all.</summary>
        public MorphDefinition NextMorph(SpeciesId species)
        {
            MorphDefinition[] morphs = MorphCatalog.For(species);
            for (int i = 0; i < morphs.Length; i++)
                if (!IsUnlocked(morphs[i].Id)) return morphs[i];
            return null;
        }

        /// <summary>
        /// A life of <paramref name="species"/> was completed (not lost). Only an Apex Elder's counts: it adds one to the
        /// bloodline and unlocks the species' next morph, if any is left.
        /// </summary>
        public bool CompleteLife(SpeciesId species, GrowthStage stage, out MorphDefinition unlocked)
        {
            unlocked = null;
            if (stage != GrowthStage.ApexElder) return false;
            data.BloodlineCount++;
            unlocked = NextMorph(species);
            if (unlocked != null) data.UnlockedMorphs.Add(unlocked.Id);
            data.LastUnlocked = unlocked != null ? unlocked.Id : MorphCatalog.DefaultId;
            return true;
        }

        /// <summary>The morph <paramref name="species"/> wears, or null for the default look.</summary>
        public MorphDefinition WornMorph(SpeciesId species)
        {
            for (int i = 0; i < data.WornMorphs.Count; i++)
            {
                MorphDefinition morph = MorphCatalog.Get(data.WornMorphs[i]);
                if (morph.Species == species) return morph;
            }
            return null;
        }

        /// <summary>Wears <paramref name="morphId"/> (empty for the default look). False when it is locked or another species'.</summary>
        public bool TryWear(SpeciesId species, string morphId)
        {
            MorphDefinition morph = MorphCatalog.Get(morphId);
            if (morph == null ? !string.IsNullOrEmpty(morphId) : morph.Species != species || !IsUnlocked(morphId)) return false;
            MorphDefinition worn = WornMorph(species);
            if (worn != null) data.WornMorphs.Remove(worn.Id);
            if (morph != null) data.WornMorphs.Add(morphId);
            return true;
        }

        /// <summary>Makes <paramref name="instinct"/> the one active instinct. False while instincts are locked.</summary>
        public bool TryPickInstinct(InstinctId instinct)
        {
            if (!InstinctsUnlocked) return false;
            ActiveInstinct = instinct;
            data.Instinct = instinct == InstinctId.None ? "" : instinct.ToString();
            return true;
        }
    }
}
