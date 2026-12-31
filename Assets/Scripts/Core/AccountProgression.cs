using System;
using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>A perk a species' life tracker can grant for one life. It is not written to the account.</summary>
    public class LifePerkDefinition
    {
        public string Id;
        public SpeciesId Species;
        public int AscendEssence;
    }

    /// <summary>The one-life perks the species trackers name.</summary>
    public static class SpeciesPowerTree
    {
        public const string MothRareBloom = "life_mo_rare_bloom";
        public const string MothPetalSlip = "life_mo_petal_slip";
        public const string MantisKillingStroke = "life_ma_killing_stroke";
        public const string MantisFrozenReed = "life_ma_frozen_reed";

        private static readonly LifePerkDefinition[] Perks =
        {
            new LifePerkDefinition { Id = MothRareBloom, Species = SpeciesId.Moth, AscendEssence = 6 },
            new LifePerkDefinition { Id = MothPetalSlip, Species = SpeciesId.Moth, AscendEssence = 4 },
            new LifePerkDefinition { Id = MantisKillingStroke, Species = SpeciesId.PrayingMantis, AscendEssence = 4 },
            new LifePerkDefinition { Id = MantisFrozenReed, Species = SpeciesId.PrayingMantis, AscendEssence = 3 },
        };

        public static LifePerkDefinition GetPerk(string id)
        {
            for (int i = 0; i < Perks.Length; i++)
                if (Perks[i].Id == id) return Perks[i];
            return null;
        }
    }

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
    /// Perks for a single life. Construct with <c>new</c>, drop it on death.
    /// </summary>
    public sealed class ActiveLifeBuild
    {
        private readonly SpeciesId species;
        private readonly List<string> perkIds = new List<string>();

        public ActiveLifeBuild(SpeciesId species)
        {
            this.species = species;
        }

        public SpeciesId Species => species;

        private bool HasPerk(string perkId)
        {
            if (string.IsNullOrEmpty(perkId)) return false;
            for (int i = 0; i < perkIds.Count; i++)
                if (perkIds[i] == perkId) return true;
            return false;
        }

        /// <summary>Grants a catalog perk for this life only. Rejects other species, unknown ids, and duplicates.</summary>
        public bool TryGrant(string perkId)
        {
            LifePerkDefinition perk = SpeciesPowerTree.GetPerk(perkId);
            if (perk == null || perk.Species != species || HasPerk(perkId)) return false;
            perkIds.Add(perkId);
            return true;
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
