using System;
using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    public enum UnlockNodeKind
    {
        Stat = 0,
        Cosmetic = 1,
    }

    /// <summary>One permanent species-tree node. Prerequisite ids are other node ids on the same species; all are required.</summary>
    public class UnlockNodeDefinition
    {
        public string Id;
        public SpeciesId Species;
        public string Name;
        public string Summary;
        public int Cost;
        public string[] Prerequisites = Array.Empty<string>();
        public UnlockNodeKind Kind;
        public StatModifier[] Modifiers = Array.Empty<StatModifier>();
        /// <summary>Art id for a cosmetic node. Empty on stat nodes.</summary>
        public string PatternId = "";
        /// <summary>
        /// Added to the ascend payout scale. 0.25 means +25% of the ascend subtotal
        /// (role base, eggs, and banked life perks). Milestone points are not scaled.
        /// </summary>
        public float AscendEssenceBonus;

        public float BonusFor(Stat stat) => StatBonuses.Sum(Modifiers, stat);
    }

    /// <summary>
    /// A buff earned during one life on a server. It is not written to the account.
    /// On death it is gone. On a successful egg-lay it contributes <see cref="AscendEssence"/>.
    /// </summary>
    public class LifePerkDefinition
    {
        public string Id;
        public SpeciesId Species;
        public string Name;
        public string Summary;
        public StatModifier[] Modifiers = Array.Empty<StatModifier>();
        public int AscendEssence;

        public float BonusFor(Stat stat) => StatBonuses.Sum(Modifiers, stat);
    }

    /// <summary>Wing and shell pattern ids. Unlocking the matching cosmetic node turns the pattern on.</summary>
    public static class CosmeticPattern
    {
        public const string DragonflyIridescentVeins = "dragonfly_iridescent_veins";
        public const string MothLunaEyespots = "moth_luna_eyespots";
        public const string MantisLichenShell = "mantis_lichen_shell";
    }

    /// <summary>Permanent nodes and one-life perks. Three or four nodes per species, including one cosmetic branch.</summary>
    public static class SpeciesPowerTree
    {
        public const string DragonflyKeenEyes = "df_keen_eyes";
        public const string DragonflyHawkerWings = "df_hawker_wings";
        public const string DragonflyPondLineage = "df_pond_lineage";
        public const string DragonflyIridescentVeins = "df_iridescent_veins";

        public const string MothBloomSense = "mo_bloom_sense";
        public const string MothDuskScales = "mo_dusk_scales";
        public const string MothNectarHoard = "mo_nectar_hoard";
        public const string MothLunaEyespots = "mo_luna_eyespots";

        public const string MantisReedStillness = "ma_reed_stillness";
        public const string MantisRaptorialArms = "ma_raptorial_arms";
        public const string MantisReedTerritory = "ma_reed_territory";
        public const string MantisLichenShell = "ma_lichen_shell";

        public const string DragonflySkyLock = "life_df_sky_lock";
        public const string DragonflyClutchDrive = "life_df_clutch_drive";
        public const string MothRareBloom = "life_mo_rare_bloom";
        public const string MothPetalSlip = "life_mo_petal_slip";
        public const string MantisKillingStroke = "life_ma_killing_stroke";
        public const string MantisFrozenReed = "life_ma_frozen_reed";

        public static readonly UnlockNodeDefinition[] Nodes =
        {
            new UnlockNodeDefinition
            {
                Id = DragonflyKeenEyes, Species = SpeciesId.Dragonfly, Kind = UnlockNodeKind.Stat,
                Name = "Keen Eyes", Cost = 15,
                Summary = "Permanent. Spot prey from further away and hold a lock more firmly.",
                Modifiers = new[]
                {
                    new StatModifier(Stat.TargetRange, 0.12f),
                    new StatModifier(Stat.AimAssist, 0.15f),
                },
            },
            new UnlockNodeDefinition
            {
                Id = DragonflyHawkerWings, Species = SpeciesId.Dragonfly, Kind = UnlockNodeKind.Stat,
                Name = "Hawker Wings", Cost = 28,
                Prerequisites = new[] { DragonflyKeenEyes },
                Summary = "Permanent. Faster flight and a shorter dart recharge.",
                Modifiers = new[]
                {
                    new StatModifier(Stat.FlySpeed, 0.10f),
                    new StatModifier(Stat.DartCooldown, -0.10f),
                },
            },
            new UnlockNodeDefinition
            {
                Id = DragonflyPondLineage, Species = SpeciesId.Dragonfly, Kind = UnlockNodeKind.Stat,
                Name = "Pond Lineage", Cost = 40,
                Prerequisites = new[] { DragonflyHawkerWings },
                Summary = "Permanent. Catches feed the next generation more, and a finished life banks a little more essence.",
                AscendEssenceBonus = 0.10f,
                Modifiers = new[]
                {
                    new StatModifier(Stat.EvolutionPointsPerCatch, 0.15f),
                    new StatModifier(Stat.FoodPerFly, 0.15f),
                },
            },
            new UnlockNodeDefinition
            {
                Id = DragonflyIridescentVeins, Species = SpeciesId.Dragonfly, Kind = UnlockNodeKind.Cosmetic,
                Name = "Iridescent Veins", Cost = 18,
                Prerequisites = new[] { DragonflyKeenEyes },
                PatternId = CosmeticPattern.DragonflyIridescentVeins,
                Summary = "Permanent wing pattern. Violet veins along the leading edge.",
            },
            new UnlockNodeDefinition
            {
                Id = MothBloomSense, Species = SpeciesId.Moth, Kind = UnlockNodeKind.Stat,
                Name = "Bloom Sense", Cost = 12,
                Summary = "Permanent. Rare blooms show up from further away, and nectar slows hunger.",
                Modifiers = new[]
                {
                    new StatModifier(Stat.TargetRange, 0.18f),
                    new StatModifier(Stat.HungerDrain, -0.08f),
                },
            },
            new UnlockNodeDefinition
            {
                Id = MothDuskScales, Species = SpeciesId.Moth, Kind = UnlockNodeKind.Stat,
                Name = "Dusk Scales", Cost = 22,
                Prerequisites = new[] { MothBloomSense },
                Summary = "Permanent. Dusk-coloured scales. Predators notice you from closer in.",
                Modifiers = new[]
                {
                    new StatModifier(Stat.BirdDetect, -0.18f),
                    new StatModifier(Stat.FishSight, -0.12f),
                },
            },
            new UnlockNodeDefinition
            {
                Id = MothNectarHoard, Species = SpeciesId.Moth, Kind = UnlockNodeKind.Stat,
                Name = "Nectar Hoard", Cost = 36,
                Prerequisites = new[] { MothDuskScales },
                Summary = "Permanent. A finished life of blooms converts into more Eco-Points, and each feeding fills more.",
                AscendEssenceBonus = 0.25f,
                Modifiers = new[] { new StatModifier(Stat.FoodPerFly, 0.25f) },
            },
            new UnlockNodeDefinition
            {
                Id = MothLunaEyespots, Species = SpeciesId.Moth, Kind = UnlockNodeKind.Cosmetic,
                Name = "Luna Eyespots", Cost = 16,
                Prerequisites = new[] { MothBloomSense },
                PatternId = CosmeticPattern.MothLunaEyespots,
                Summary = "Permanent wing pattern. Pale eyespots that break up a moth's silhouette.",
            },
            new UnlockNodeDefinition
            {
                Id = MantisReedStillness, Species = SpeciesId.PrayingMantis, Kind = UnlockNodeKind.Stat,
                Name = "Reed Stillness", Cost = 20,
                Summary = "Permanent. Holding in the reeds, predators spot you from closer in.",
                Modifiers = new[]
                {
                    new StatModifier(Stat.FishSight, -0.15f),
                    new StatModifier(Stat.BirdDetect, -0.10f),
                },
            },
            new UnlockNodeDefinition
            {
                Id = MantisRaptorialArms, Species = SpeciesId.PrayingMantis, Kind = UnlockNodeKind.Stat,
                Name = "Raptorial Arms", Cost = 32,
                Prerequisites = new[] { MantisReedStillness },
                Summary = "Permanent. A longer, quicker killing strike.",
                Modifiers = new[]
                {
                    new StatModifier(Stat.NymphStrikeReach, 0.20f),
                    new StatModifier(Stat.NymphStrikeCooldown, -0.12f),
                    new StatModifier(Stat.CatchRadius, 0.10f),
                },
            },
            new UnlockNodeDefinition
            {
                Id = MantisReedTerritory, Species = SpeciesId.PrayingMantis, Kind = UnlockNodeKind.Stat,
                Name = "Reed Territory", Cost = 45,
                Prerequisites = new[] { MantisRaptorialArms },
                Summary = "Permanent. Claimed reeds. You close ground faster, and an ootheca banks a little more essence.",
                AscendEssenceBonus = 0.10f,
                Modifiers = new[]
                {
                    new StatModifier(Stat.NymphSwimSpeed, 0.08f),
                    new StatModifier(Stat.CatchRadius, 0.12f),
                },
            },
            new UnlockNodeDefinition
            {
                Id = MantisLichenShell, Species = SpeciesId.PrayingMantis, Kind = UnlockNodeKind.Cosmetic,
                Name = "Lichen Shell", Cost = 22,
                Prerequisites = new[] { MantisReedStillness },
                PatternId = CosmeticPattern.MantisLichenShell,
                Summary = "Permanent shell pattern. Lichen mottling for the ambush posture.",
            },
        };

        public static readonly LifePerkDefinition[] Perks =
        {
            new LifePerkDefinition
            {
                Id = DragonflySkyLock, Species = SpeciesId.Dragonfly,
                Name = "Hawker's Lock", AscendEssence = 3,
                Summary = "This life. Lock from further away. Banks a little essence if you lay eggs.",
                Modifiers = new[]
                {
                    new StatModifier(Stat.TargetRange, 0.15f),
                    new StatModifier(Stat.AimAssist, 0.20f),
                },
            },
            new LifePerkDefinition
            {
                Id = DragonflyClutchDrive, Species = SpeciesId.Dragonfly,
                Name = "Clutch Drive", AscendEssence = 3,
                Summary = "This life. Faster flight and slower hunger on the way back to the pond.",
                Modifiers = new[]
                {
                    new StatModifier(Stat.FlySpeed, 0.08f),
                    new StatModifier(Stat.HungerDrain, -0.10f),
                },
            },
            new LifePerkDefinition
            {
                Id = MothRareBloom, Species = SpeciesId.Moth,
                Name = "Rare Bloom", AscendEssence = 6,
                Summary = "This life. A rich bloom. Banks the most essence of the one-life perks if you lay eggs.",
                Modifiers = new[]
                {
                    new StatModifier(Stat.FoodPerFly, 0.35f),
                    new StatModifier(Stat.HungerDrain, -0.15f),
                },
            },
            new LifePerkDefinition
            {
                Id = MothPetalSlip, Species = SpeciesId.Moth,
                Name = "Petal Slip", AscendEssence = 4,
                Summary = "This life. Harder for birds to read, and a little quicker off the flower.",
                Modifiers = new[]
                {
                    new StatModifier(Stat.BirdDetect, -0.20f),
                    new StatModifier(Stat.FlySpeed, 0.06f),
                },
            },
            new LifePerkDefinition
            {
                Id = MantisKillingStroke, Species = SpeciesId.PrayingMantis,
                Name = "Killing Stroke", AscendEssence = 4,
                Summary = "This life. The ambush strike reaches further and the basket is wider.",
                Modifiers = new[]
                {
                    new StatModifier(Stat.NymphStrikeReach, 0.18f),
                    new StatModifier(Stat.CatchRadius, 0.15f),
                },
            },
            new LifePerkDefinition
            {
                Id = MantisFrozenReed, Species = SpeciesId.PrayingMantis,
                Name = "Frozen Reed", AscendEssence = 3,
                Summary = "This life. Almost still. Fish and birds notice you from closer in.",
                Modifiers = new[]
                {
                    new StatModifier(Stat.FishSight, -0.20f),
                    new StatModifier(Stat.BirdDetect, -0.12f),
                },
            },
        };

        static SpeciesPowerTree()
        {
            ValidateNodes();
            ValidatePerks();
        }

        public static UnlockNodeDefinition GetNode(string id)
        {
            int index = IndexOfNode(id);
            return index < 0 ? null : Nodes[index];
        }

        public static LifePerkDefinition GetPerk(string id)
        {
            int index = IndexOfPerk(id);
            return index < 0 ? null : Perks[index];
        }

        public static void CopyNodes(SpeciesId species, List<UnlockNodeDefinition> into)
        {
            if (into == null) throw new ArgumentNullException(nameof(into));
            into.Clear();
            for (int i = 0; i < Nodes.Length; i++)
                if (Nodes[i].Species == species) into.Add(Nodes[i]);
        }

        public static void CopyPerks(SpeciesId species, List<LifePerkDefinition> into)
        {
            if (into == null) throw new ArgumentNullException(nameof(into));
            into.Clear();
            for (int i = 0; i < Perks.Length; i++)
                if (Perks[i].Species == species) into.Add(Perks[i]);
        }

        private static int IndexOfNode(string id)
        {
            if (string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < Nodes.Length; i++)
                if (Nodes[i].Id == id) return i;
            return -1;
        }

        private static int IndexOfPerk(string id)
        {
            if (string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < Perks.Length; i++)
                if (Perks[i].Id == id) return i;
            return -1;
        }

        private static void ValidateNodes()
        {
            for (int i = 0; i < Nodes.Length; i++)
            {
                UnlockNodeDefinition node = Nodes[i];
                if (node == null || string.IsNullOrEmpty(node.Id) || string.IsNullOrEmpty(node.Name))
                    throw new InvalidOperationException("Species power tree has a node without an id.");
                if (node.Cost < 0)
                    throw new InvalidOperationException("Node '" + node.Id + "' has a negative cost.");
                if (SpeciesCatalog.Get(node.Species) == null)
                    throw new InvalidOperationException("Node '" + node.Id + "' has no species.");
                if (node.Modifiers == null || node.Prerequisites == null)
                    throw new InvalidOperationException("Node '" + node.Id + "' needs modifier and prerequisite arrays.");
                if (node.Kind == UnlockNodeKind.Cosmetic && string.IsNullOrEmpty(node.PatternId))
                    throw new InvalidOperationException("Cosmetic node '" + node.Id + "' needs a pattern id.");
                if (node.Kind == UnlockNodeKind.Stat && !string.IsNullOrEmpty(node.PatternId))
                    throw new InvalidOperationException("Stat node '" + node.Id + "' should not carry a pattern id.");

                for (int j = 0; j < i; j++)
                {
                    if (Nodes[j].Id == node.Id)
                        throw new InvalidOperationException("Duplicate species power-tree node id '" + node.Id + "'.");
                    if (node.Kind == UnlockNodeKind.Cosmetic
                        && Nodes[j].Kind == UnlockNodeKind.Cosmetic
                        && Nodes[j].PatternId == node.PatternId)
                        throw new InvalidOperationException("Duplicate cosmetic pattern '" + node.PatternId + "'.");
                }

                for (int p = 0; p < node.Prerequisites.Length; p++)
                {
                    int prior = IndexOfNode(node.Prerequisites[p]);
                    if (prior < 0 || prior == i)
                        throw new InvalidOperationException("Node '" + node.Id + "' has a bad prerequisite.");
                    if (Nodes[prior].Species != node.Species)
                        throw new InvalidOperationException("Node '" + node.Id + "' requires a node from another species.");
                }
            }

            byte[] state = new byte[Nodes.Length];
            for (int i = 0; i < Nodes.Length; i++)
                if (state[i] == 0) WalkPrerequisites(i, state);
        }

        private static void WalkPrerequisites(int index, byte[] state)
        {
            state[index] = 1;
            string[] prerequisites = Nodes[index].Prerequisites;
            for (int p = 0; p < prerequisites.Length; p++)
            {
                int next = IndexOfNode(prerequisites[p]);
                if (next < 0) continue;
                if (state[next] == 1)
                    throw new InvalidOperationException("Species power tree cycles through '" + Nodes[index].Id + "'.");
                if (state[next] == 0) WalkPrerequisites(next, state);
            }
            state[index] = 2;
        }

        private static void ValidatePerks()
        {
            for (int i = 0; i < Perks.Length; i++)
            {
                LifePerkDefinition perk = Perks[i];
                if (perk == null || string.IsNullOrEmpty(perk.Id) || perk.Modifiers == null)
                    throw new InvalidOperationException("Life perk catalog has an incomplete row.");
                if (perk.AscendEssence < 0)
                    throw new InvalidOperationException("Life perk '" + perk.Id + "' banks negative essence.");
                if (SpeciesCatalog.Get(perk.Species) == null)
                    throw new InvalidOperationException("Life perk '" + perk.Id + "' has no species.");
                for (int j = 0; j < i; j++)
                {
                    if (Perks[j].Id == perk.Id)
                        throw new InvalidOperationException("Duplicate life perk id '" + perk.Id + "'.");
                }
            }
        }
    }

    /// <summary>
    /// Tuning for <see cref="AccountProgressionService.RecordLifeCompleted"/>.
    /// Foragers bank the most: a moth life is how a new account affords the mantis.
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
    /// Permanent account progress. Starter species stay unlocked even when <see cref="UnlockedSpecies"/> is empty,
    /// which is what an old lineage.json looks like after load.
    /// </summary>
    [Serializable]
    public class AccountProgressionData
    {
        /// <summary>Permanent Eco-Points, also called Species Essence. Shared across servers and lives.</summary>
        public int EcoPoints;
        /// <summary><see cref="SpeciesId"/> values bought with Eco-Points. Starters are not required in this list.</summary>
        public List<int> UnlockedSpecies = new List<int>();
        public List<string> UnlockedNodeIds = new List<string>();
        /// <summary>Parts evolution XP per species (save version 3). Older saves load this empty: every species at level 1.</summary>
        public List<SpeciesEvolutionRecord> SpeciesEvolution = new List<SpeciesEvolutionRecord>();
        /// <summary>Permanent <see cref="CatalogPart"/> ids (save version 3). Own-species defaults are usable without being listed.</summary>
        public List<string> UnlockedPartIds = new List<string>();
        /// <summary>Last equipped parts per species (save version 3). Empty means default parts.</summary>
        public List<SpeciesLoadoutRecord> Loadouts = new List<SpeciesLoadoutRecord>();

        /// <summary>JsonUtility leaves missing lists null. Call this after any load before reading them.</summary>
        public static void Normalize(AccountProgressionData data)
        {
            if (data == null) return;
            if (data.UnlockedSpecies == null) data.UnlockedSpecies = new List<int>();
            if (data.UnlockedNodeIds == null) data.UnlockedNodeIds = new List<string>();
            if (data.SpeciesEvolution == null) data.SpeciesEvolution = new List<SpeciesEvolutionRecord>();
            if (data.UnlockedPartIds == null) data.UnlockedPartIds = new List<string>();
            if (data.Loadouts == null) data.Loadouts = new List<SpeciesLoadoutRecord>();

            data.SpeciesEvolution.RemoveAll(record => record == null);
            for (int i = 0; i < data.SpeciesEvolution.Count; i++)
                if (data.SpeciesEvolution[i].Xp < 0) data.SpeciesEvolution[i].Xp = 0;
            data.Loadouts.RemoveAll(record => record == null);
            for (int i = 0; i < data.Loadouts.Count; i++)
                if (data.Loadouts[i].PartIds == null) data.Loadouts[i].PartIds = new List<string>();
        }
    }

    /// <summary>
    /// Perks for a single life. Construct with <c>new</c>, drop it on death.
    /// <see cref="BonusFor"/> and <see cref="SumAscendEssence"/> do not allocate.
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
        public int PerkCount => perkIds.Count;

        public bool HasPerk(string perkId)
        {
            if (string.IsNullOrEmpty(perkId)) return false;
            for (int i = 0; i < perkIds.Count; i++)
                if (perkIds[i] == perkId) return true;
            return false;
        }

        public string PerkIdAt(int index)
        {
            if ((uint)index >= (uint)perkIds.Count) return null;
            return perkIds[index];
        }

        /// <summary>Grants a catalog perk for this life only. Rejects other species, unknown ids, and duplicates.</summary>
        public bool TryGrant(string perkId)
        {
            LifePerkDefinition perk = SpeciesPowerTree.GetPerk(perkId);
            if (perk == null || perk.Species != species || HasPerk(perkId)) return false;
            perkIds.Add(perkId);
            return true;
        }

        public void Clear() => perkIds.Clear();

        public float BonusFor(Stat stat)
        {
            float bonus = 0f;
            for (int i = 0; i < perkIds.Count; i++)
            {
                LifePerkDefinition perk = SpeciesPowerTree.GetPerk(perkIds[i]);
                if (perk != null) bonus += perk.BonusFor(stat);
            }
            return bonus;
        }

        public int SumAscendEssence()
        {
            int total = 0;
            for (int i = 0; i < perkIds.Count; i++)
            {
                LifePerkDefinition perk = SpeciesPowerTree.GetPerk(perkIds[i]);
                if (perk != null) total += perk.AscendEssence;
            }
            return total;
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

    /// <summary>What one <see cref="AccountProgressionService.RecordLifeCompleted"/> call banked.</summary>
    public readonly struct LifeReward
    {
        public readonly int MilestonePoints;
        public readonly int AscendPoints;
        public readonly int EcoPointsAwarded;
        public readonly int EcoPointsTotal;
        public readonly bool Ascended;

        public LifeReward(int milestonePoints, int ascendPoints, int ecoPointsAwarded, int ecoPointsTotal, bool ascended)
        {
            MilestonePoints = milestonePoints;
            AscendPoints = ascendPoints;
            EcoPointsAwarded = ecoPointsAwarded;
            EcoPointsTotal = ecoPointsTotal;
            Ascended = ascended;
        }
    }

    /// <summary>
    /// Rules for one account. Construct with <c>new</c> and keep the instance; there is no singleton and no scene lookup.
    /// Not thread-safe. A server keeps one instance per account on the simulation thread.
    /// Permanent unlocks live on <see cref="AccountProgressionData"/>. One-life buffs stay on <see cref="ActiveLifeBuild"/>
    /// and are not saved. Stat results are a multiplier for the inspector baseline
    /// (<c>base * StatMultiplier</c>), separate from <see cref="Traits"/> so single-player lineage maths stay put.
    /// The floor matches <see cref="Traits"/>: stacked penalties cannot zero a stat.
    /// </summary>
    public sealed class AccountProgressionService
    {
        public const float MinStatMultiplier = 0.2f;

        private readonly AccountProgressionData data;

        public AccountProgressionService(AccountProgressionData data)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            AccountProgressionData.Normalize(data);
            this.data = data;
        }

        public int EcoPoints => data.EcoPoints;

        public bool IsSpeciesUnlocked(SpeciesId species)
        {
            SpeciesDefinition definition = SpeciesCatalog.Get(species);
            if (definition == null) return false;
            if (definition.StartsUnlocked) return true;
            return OwnsSpecies(species);
        }

        public bool CanUnlockSpecies(SpeciesId species)
        {
            SpeciesDefinition definition = SpeciesCatalog.Get(species);
            if (definition == null || definition.StartsUnlocked) return false;
            if (OwnsSpecies(species)) return false;
            return data.EcoPoints >= definition.UnlockCost;
        }

        public bool TryUnlockSpecies(SpeciesId species)
        {
            if (!CanUnlockSpecies(species)) return false;
            SpeciesDefinition definition = SpeciesCatalog.Get(species);
            data.EcoPoints -= definition.UnlockCost;
            data.UnlockedSpecies.Add((int)species);
            return true;
        }

        public bool IsNodeUnlocked(string nodeId) => ContainsNode(nodeId);

        public bool CanUnlockNode(string nodeId)
        {
            UnlockNodeDefinition node = SpeciesPowerTree.GetNode(nodeId);
            if (node == null || ContainsNode(node.Id)) return false;
            if (!IsSpeciesUnlocked(node.Species)) return false;
            if (!PrerequisitesMet(node)) return false;
            return data.EcoPoints >= node.Cost;
        }

        public bool TryUnlockNode(string nodeId)
        {
            if (!CanUnlockNode(nodeId)) return false;
            UnlockNodeDefinition node = SpeciesPowerTree.GetNode(nodeId);
            data.EcoPoints -= node.Cost;
            data.UnlockedNodeIds.Add(node.Id);
            return true;
        }

        public bool IsPatternUnlocked(string patternId)
        {
            if (string.IsNullOrEmpty(patternId)) return false;
            for (int i = 0; i < SpeciesPowerTree.Nodes.Length; i++)
            {
                UnlockNodeDefinition node = SpeciesPowerTree.Nodes[i];
                if (node.Kind != UnlockNodeKind.Cosmetic || node.PatternId != patternId) continue;
                if (ContainsNode(node.Id)) return true;
            }
            return false;
        }

        public void CopyUnlockedSpecies(List<SpeciesId> into)
        {
            if (into == null) throw new ArgumentNullException(nameof(into));
            into.Clear();
            for (int i = 0; i < SpeciesCatalog.All.Length; i++)
            {
                SpeciesId id = SpeciesCatalog.All[i].Id;
                if (IsSpeciesUnlocked(id)) into.Add(id);
            }
        }

        /// <summary>
        /// Species baseline, unlocked permanent nodes, and this life's perks, as a multiplier.
        /// A life built for another species contributes nothing. Does not allocate.
        /// </summary>
        public float StatMultiplier(SpeciesId species, Stat stat, ActiveLifeBuild life)
        {
            SpeciesDefinition definition = SpeciesCatalog.Get(species);
            if (definition == null) return 1f;

            float bonus = definition.BonusFor(stat);
            for (int i = 0; i < SpeciesPowerTree.Nodes.Length; i++)
            {
                UnlockNodeDefinition node = SpeciesPowerTree.Nodes[i];
                if (node.Species != species || node.Kind != UnlockNodeKind.Stat) continue;
                if (!ContainsNode(node.Id)) continue;
                bonus += node.BonusFor(stat);
            }

            if (life != null && life.Species == species)
                bonus += life.BonusFor(stat);

            float multiplier = 1f + bonus;
            return multiplier < MinStatMultiplier ? MinStatMultiplier : multiplier;
        }

        /// <summary>
        /// Banks permanent Eco-Points for one finished life. Call once; a second call pays again.
        /// Read the life build before <see cref="ActiveLifeBuild.Clear"/>. Perk essence is included only when
        /// <see cref="LifeCompletion.Ascended"/> is set and the build is the same species.
        /// Milestone points always apply, capped at that species' milestone list.
        /// </summary>
        public LifeReward RecordLifeCompleted(in LifeCompletion completion, ActiveLifeBuild life)
        {
            SpeciesDefinition species = SpeciesCatalog.Get(completion.Species);
            if (species == null)
                return new LifeReward(0, 0, 0, data.EcoPoints, false);

            int milestones = completion.SurvivalMilestones;
            if (milestones < 0) milestones = 0;
            int milestoneCap = SpeciesCatalog.MilestoneCount(completion.Species);
            if (milestoneCap > LifeEssenceRules.MaxCountedMilestones)
                milestoneCap = LifeEssenceRules.MaxCountedMilestones;
            if (milestones > milestoneCap) milestones = milestoneCap;

            int eggs = 0;
            int perkBank = 0;
            if (completion.Ascended)
            {
                eggs = completion.EggsLaid;
                if (eggs < 0) eggs = 0;
                else if (eggs > LifeEssenceRules.MaxCountedEggs) eggs = LifeEssenceRules.MaxCountedEggs;
                if (life != null && life.Species == completion.Species)
                    perkBank = life.SumAscendEssence();
            }

            int milestonePoints = milestones * LifeEssenceRules.EssencePerMilestone;
            int ascendPoints = 0;
            if (completion.Ascended)
            {
                float subtotal = LifeEssenceRules.AscendBase(species.Role)
                    + eggs * LifeEssenceRules.EssencePerEgg
                    + perkBank;
                ascendPoints = RoundPositive(subtotal * AscendScale(completion.Species));
            }

            long awardedLong = (long)milestonePoints + ascendPoints;
            if (awardedLong > int.MaxValue) awardedLong = int.MaxValue;
            if (awardedLong < 0) awardedLong = 0;
            int awarded = (int)awardedLong;

            long next = (long)data.EcoPoints + awarded;
            if (next > int.MaxValue) next = int.MaxValue;
            if (next < int.MinValue) next = int.MinValue;
            data.EcoPoints = (int)next;

            return new LifeReward(milestonePoints, ascendPoints, awarded, data.EcoPoints, completion.Ascended);
        }

        private bool OwnsSpecies(SpeciesId species)
        {
            int id = (int)species;
            List<int> owned = data.UnlockedSpecies;
            for (int i = 0; i < owned.Count; i++)
                if (owned[i] == id) return true;
            return false;
        }

        private bool ContainsNode(string nodeId)
        {
            if (string.IsNullOrEmpty(nodeId)) return false;
            List<string> owned = data.UnlockedNodeIds;
            for (int i = 0; i < owned.Count; i++)
                if (owned[i] == nodeId) return true;
            return false;
        }

        private bool PrerequisitesMet(UnlockNodeDefinition node)
        {
            for (int i = 0; i < node.Prerequisites.Length; i++)
                if (!ContainsNode(node.Prerequisites[i])) return false;
            return true;
        }

        private float AscendScale(SpeciesId species)
        {
            float bonus = 0f;
            for (int i = 0; i < SpeciesPowerTree.Nodes.Length; i++)
            {
                UnlockNodeDefinition node = SpeciesPowerTree.Nodes[i];
                if (node.Species != species || !ContainsNode(node.Id)) continue;
                bonus += node.AscendEssenceBonus;
            }
            float scale = 1f + bonus;
            return scale < 0f ? 0f : scale;
        }

        private static int RoundPositive(float value)
        {
            if (value <= 0f || float.IsNaN(value)) return 0;
            if (value >= int.MaxValue) return int.MaxValue;
            return (int)(value + 0.5f);
        }
    }
}
