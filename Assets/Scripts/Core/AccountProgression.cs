using System;
using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Tuning for <see cref="AccountProgressionService.RecordLifeCompleted"/>.
    /// Foragers bank the most.
    /// </summary>
    public static class LifeEssenceRules
    {
        public const int EssencePerMilestone = 4;
        public const int EssencePerEgg = 5;
        public const int MaxCountedMilestones = 6;
        public const int MaxCountedEggs = 8;
        public const int AerialPredatorAscendBase = 12;
        public const int AmbushPredatorAscendBase = 16;
        public const int PassiveForagerAscendBase = 20;

        public static int AscendBase(SpeciesRole role)
        {
            switch (role)
            {
                case SpeciesRole.PassiveForager:
                    return PassiveForagerAscendBase;
                case SpeciesRole.AmbushPredator:
                    return AmbushPredatorAscendBase;
                case SpeciesRole.AerialPredator:
                    return AerialPredatorAscendBase;
                default:
                    return 0;
            }
        }
    }

    /// <summary>
    /// The permanent account: Eco-Points, plus what older versions let players buy with them.
    /// </summary>
    [Serializable]
    public class AccountProgressionData
    {
        /// <summary>Permanent Eco-Points, also called Species Essence. Shared across servers and lives.</summary>
        public int EcoPoints;
        /// <summary>
        /// Species and power-tree nodes from older saves. Nothing reads them now; they stay so those files load, and are
        /// written back, whole.
        /// </summary>
        public List<int> UnlockedSpecies = new List<int>();
        public List<string> UnlockedNodeIds = new List<string>();
        /// <summary>
        /// This and the next two are from saves made while finished lives unlocked parts (save version 3). Nothing reads them
        /// now; they stay so those files load, and are written back, whole.
        /// </summary>
        public List<SpeciesEvolutionRecord> SpeciesEvolution = new List<SpeciesEvolutionRecord>();
        public List<string> UnlockedPartIds = new List<string>();
        public List<string> ReachedMilestoneIds = new List<string>();

        /// <summary>JsonUtility leaves missing lists null. Call this after any load before reading them.</summary>
        public static void Normalize(AccountProgressionData data)
        {
            if (data == null) return;
            if (data.UnlockedSpecies == null) data.UnlockedSpecies = new List<int>();
            if (data.UnlockedNodeIds == null) data.UnlockedNodeIds = new List<string>();
            if (data.SpeciesEvolution == null) data.SpeciesEvolution = new List<SpeciesEvolutionRecord>();
            if (data.UnlockedPartIds == null) data.UnlockedPartIds = new List<string>();
            if (data.ReachedMilestoneIds == null) data.ReachedMilestoneIds = new List<string>();

            data.SpeciesEvolution.RemoveAll(record => record == null);
            for (int i = 0; i < data.SpeciesEvolution.Count; i++)
                if (data.SpeciesEvolution[i].Xp < 0) data.SpeciesEvolution[i].Xp = 0;
        }
    }

    /// <summary>
    /// One life coming to an end. Call <see cref="AccountProgressionService.RecordLifeCompleted"/> once with this.
    /// <see cref="Ascended"/> means the life goal landed: pond eggs, a bloom clutch, or an ootheca.
    /// Eggs are ignored unless that happened. Milestones still pay on a death.
    /// </summary>
    public readonly struct LifeCompletion
    {
        public readonly SpeciesId Species;
        public readonly bool Ascended;
        public readonly int EggsLaid;
        public readonly int SurvivalMilestones;

        public LifeCompletion(SpeciesId species, bool ascended, int eggsLaid, int survivalMilestones)
        {
            Species = species;
            Ascended = ascended;
            EggsLaid = eggsLaid;
            SurvivalMilestones = survivalMilestones;
        }
    }

    /// <summary>
    /// Rules for one account. Construct with <c>new</c> and keep the instance; there is no singleton and no scene lookup.
    /// Not thread-safe. A server keeps one instance per account on the simulation thread.
    /// </summary>
    public sealed class AccountProgressionService
    {
        /// <summary>The floor every stat multiplier shares, so stacked penalties cannot zero a stat.</summary>
        public const float MinStatMultiplier = 0.2f;

        private readonly AccountProgressionData data;

        public AccountProgressionService(AccountProgressionData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            AccountProgressionData.Normalize(data);
            this.data = data;
        }

        /// <summary>
        /// Banks permanent Eco-Points for one finished life. Call once; a second call pays again.
        /// Milestone points always apply, capped at that species' milestone list.
        /// </summary>
        public void RecordLifeCompleted(in LifeCompletion completion)
        {
            SpeciesDefinition species = SpeciesCatalog.Get(completion.Species);
            if (species == null) return;

            int milestones = completion.SurvivalMilestones;
            if (milestones < 0) milestones = 0;
            int milestoneCap = SpeciesCatalog.MilestoneCount(completion.Species);
            if (milestoneCap > LifeEssenceRules.MaxCountedMilestones)
                milestoneCap = LifeEssenceRules.MaxCountedMilestones;
            if (milestones > milestoneCap) milestones = milestoneCap;

            int milestonePoints = milestones * LifeEssenceRules.EssencePerMilestone;
            int ascendPoints = 0;
            if (completion.Ascended)
            {
                int eggs = completion.EggsLaid;
                if (eggs < 0) eggs = 0;
                else if (eggs > LifeEssenceRules.MaxCountedEggs) eggs = LifeEssenceRules.MaxCountedEggs;
                ascendPoints = LifeEssenceRules.AscendBase(species.Role) + eggs * LifeEssenceRules.EssencePerEgg;
            }

            long next = (long)data.EcoPoints + milestonePoints + ascendPoints;
            data.EcoPoints = next > int.MaxValue ? int.MaxValue : (int)next;
        }
    }
}
