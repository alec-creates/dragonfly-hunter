using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>Every number that evolution can change. Gameplay scripts ask <see cref="Traits.Get"/> for these.</summary>
    public enum Stat
    {
        NymphSwimSpeed,
        NymphStrikeReach,
        NymphStrikeCooldown,
        NymphGrowthPerCatch,
        EvolutionPointsPerCatch,
        FlySpeed,
        DartCooldown,
        TargetRange,
        AimAssist,
        CatchRadius,
        FoodPerFly,
        FishSight,
        BirdDetect,
        HungerDrain,
        NymphDashSpeed,
        NymphDashDuration,
        // Added for parts evolution. Appended so existing values keep their numbers.
        /// <summary>How far away other players and NPCs can hear you.</summary>
        Noise,
        /// <summary>How far away other players and NPCs can spot you.</summary>
        Visibility,
        BiteDamage,
        /// <summary>Carried weight. Gameplay turns it into slower acceleration and flight.</summary>
        Weight,
        TurnSpeed,
        /// <summary>How wide an arc around you threats are noticed in.</summary>
        SideAwareness,
        /// <summary>Adult strike and grab reach, separate from the nymph labium.</summary>
        StrikeReach,
    }

    /// <summary>Mechanical mutations that gameplay scripts ask about by name. Stat bumps stay on <see cref="StatModifier"/>.</summary>
    [System.Flags]
    public enum MutationHook
    {
        None = 0,
        ReedAmbush = 1,
        MoltHusk = 2,
        ThermalGlide = 4,
    }

    public enum BodyPart { Eyes, Wings, Jaws, Legs }

    /// <summary>Which hunt a rare prey belongs to. Ordinary mutations leave this unused.</summary>
    public enum PreyStage { Nymph, Adult }

    /// <summary>A percentage change to one stat. Bonus 0.2 = +20%, -0.25 = -25%.</summary>
    [Serializable]
    public struct StatModifier
    {
        public Stat Stat;
        public float Bonus;

        public StatModifier(Stat stat, float bonus)
        {
            Stat = stat;
            Bonus = bonus;
        }
    }

    /// <summary>A body part the player levels up with evolution points. Each tier applies <see cref="PerTier"/> again.</summary>
    public class PartDefinition
    {
        public BodyPart Part;
        public string Name;
        public string Summary;
        public int[] TierCosts;
        public StatModifier[] PerTier;
    }

    /// <summary>
    /// A trait offered between generations. One of three is picked each time.
    /// Rare genes stay out of that offer until their prey is eaten.
    /// </summary>
    public class MutationDefinition
    {
        public string Id;
        public string Name;
        public string Description;
        public StatModifier[] Modifiers = Array.Empty<StatModifier>();
        /// <summary>Predator hits survived per life stage (nymph, adult).</summary>
        public int Shields;
        /// <summary>Build-defining behaviour, separate from the percentage modifiers.</summary>
        public MutationHook Hook;
        /// <summary>When true, the mutation offer skips this until <see cref="GameSession.UnlockGene"/>.</summary>
        public bool RequiresUnlock;
        /// <summary>Prey that teaches this gene. Empty unless <see cref="RequiresUnlock"/> is set.</summary>
        public string SourceSpecies;
        /// <summary>Life stage of <see cref="SourceSpecies"/>.</summary>
        public PreyStage SourceStage;
    }

    /// <summary>
    /// All body parts and mutations in one place, so balancing happens in a single file.
    /// Kept as code for now; these can move to ScriptableObjects once designers need to edit them in the Inspector.
    /// </summary>
    public static class EvolutionCatalog
    {
        public const int MaxTier = 3;

        public static readonly PartDefinition[] Parts =
        {
            new PartDefinition
            {
                Part = BodyPart.Eyes, Name = "Eyes",
                Summary = "Spot prey from further away; stronger aim assist",
                TierCosts = new[] { 10, 20, 35 },
                PerTier = new[] { new StatModifier(Stat.TargetRange, 0.25f), new StatModifier(Stat.AimAssist, 0.3f) },
            },
            new PartDefinition
            {
                Part = BodyPart.Wings, Name = "Wings",
                Summary = "Faster flight and a quicker dart recharge",
                TierCosts = new[] { 10, 20, 35 },
                PerTier = new[] { new StatModifier(Stat.FlySpeed, 0.1f), new StatModifier(Stat.DartCooldown, -0.12f) },
            },
            new PartDefinition
            {
                Part = BodyPart.Jaws, Name = "Jaws",
                Summary = "Longer nymph strike; more EP and food per catch",
                TierCosts = new[] { 10, 20, 35 },
                PerTier = new[]
                {
                    new StatModifier(Stat.NymphStrikeReach, 0.2f),
                    new StatModifier(Stat.EvolutionPointsPerCatch, 0.2f),
                    new StatModifier(Stat.FoodPerFly, 0.2f),
                },
            },
            new PartDefinition
            {
                Part = BodyPart.Legs, Name = "Legs",
                Summary = "Bigger catch basket; nymph crawls and strikes faster",
                TierCosts = new[] { 10, 20, 35 },
                PerTier = new[]
                {
                    new StatModifier(Stat.CatchRadius, 0.25f),
                    new StatModifier(Stat.NymphStrikeCooldown, -0.15f),
                    new StatModifier(Stat.NymphSwimSpeed, 0.08f),
                },
            },
        };

        /// <summary>Bonus EP when Reed Ambush catches a tadpole from cover.</summary>
        public const int ReedAmbushBonusEp = 4;

        // Rare-prey genes. Part B puts these ids on RarePreyGene; the strings are the save keys.
        public const string ChitinPlatingId = "chitin_plating";
        public const string JetFinId = "jet_fin";
        public const string TurboWingsId = "turbo_wings";
        public const string LuminousSightId = "luminous_sight";

        public static readonly MutationDefinition[] Mutations =
        {
            new MutationDefinition
            {
                Id = "iridescent_wings", Name = "Iridescent Wings",
                Description = "Shimmering wings confuse birds. Birds spot you from 30% closer.",
                Modifiers = new[] { new StatModifier(Stat.BirdDetect, -0.3f) },
            },
            new MutationDefinition
            {
                Id = "camouflage", Name = "Mud Camouflage",
                Description = "Blotchy colouring. Fish see you from 30% closer.",
                Modifiers = new[] { new StatModifier(Stat.FishSight, -0.3f) },
            },
            new MutationDefinition
            {
                Id = "streamlined", Name = "Streamlined Body",
                Description = "Nymph swims 15% faster.",
                Modifiers = new[] { new StatModifier(Stat.NymphSwimSpeed, 0.15f) },
            },
            new MutationDefinition
            {
                Id = "hunters_instinct", Name = "Hunter's Instinct",
                Description = "Lock onto flies from 30% further away.",
                Modifiers = new[] { new StatModifier(Stat.TargetRange, 0.3f) },
            },
            new MutationDefinition
            {
                Id = "hollow_veins", Name = "Hollow Wing Veins",
                Description = "Dart recharges 25% faster.",
                Modifiers = new[] { new StatModifier(Stat.DartCooldown, -0.25f) },
            },
            new MutationDefinition
            {
                Id = "big_appetite", Name = "Big Appetite",
                Description = "Each fly fills 50% more of your food bar.",
                Modifiers = new[] { new StatModifier(Stat.FoodPerFly, 0.5f) },
            },
            new MutationDefinition
            {
                Id = "quick_metabolism", Name = "Quick Metabolism",
                Description = "Nymph grows 25% faster from each tadpole.",
                Modifiers = new[] { new StatModifier(Stat.NymphGrowthPerCatch, 0.25f) },
            },
            new MutationDefinition
            {
                Id = "spiked_labium", Name = "Spiked Labium",
                Description = "Nymph strike reaches 25% further.",
                Modifiers = new[] { new StatModifier(Stat.NymphStrikeReach, 0.25f) },
            },
            new MutationDefinition
            {
                Id = "thick_exoskeleton", Name = "Thick Exoskeleton",
                Description = "Survive one predator attack in each life stage.",
                Shields = 1,
            },
            new MutationDefinition
            {
                Id = "reed_ambush", Name = "Reed Ambush",
                Description = "Strike a tadpole while hidden in reeds, or just after leaving them, for +4 EP and a fresh jet dash.",
                Hook = MutationHook.ReedAmbush,
            },
            new MutationDefinition
            {
                Id = "molt_husk", Name = "Molt Husk",
                Description = "Survive one predator hit each life stage. The shed husk stuns that predator and throws you clear.",
                Shields = 1,
                Hook = MutationHook.MoltHusk,
            },
            new MutationDefinition
            {
                Id = "hyper_metabolism", Name = "Hyper Metabolism",
                Description = "Fly 18% faster and recharge the dart 20% sooner, but hunger drains 40% faster.",
                Modifiers = new[]
                {
                    new StatModifier(Stat.FlySpeed, 0.18f),
                    new StatModifier(Stat.DartCooldown, -0.2f),
                    new StatModifier(Stat.HungerDrain, 0.4f),
                },
            },
            new MutationDefinition
            {
                Id = "thermal_glide", Name = "Thermal Glide",
                Description = "While hovering or gliding slowly, hunger drains much less and the dart recharges faster.",
                Hook = MutationHook.ThermalGlide,
            },
            new MutationDefinition
            {
                Id = ChitinPlatingId, Name = "Chitin Plating",
                Description = "Plates from an armored larva. Survive one extra hit each life stage, and the nymph swims faster.",
                Modifiers = new[] { new StatModifier(Stat.NymphSwimSpeed, 0.12f) },
                Shields = 1,
                RequiresUnlock = true,
                SourceSpecies = "Armored Beetle Larva",
                SourceStage = PreyStage.Nymph,
            },
            new MutationDefinition
            {
                Id = JetFinId, Name = "Jet Fin",
                Description = "A harder, longer nymph jet, and a faster cruise between dashes.",
                Modifiers = new[]
                {
                    new StatModifier(Stat.NymphDashSpeed, 0.4f),
                    new StatModifier(Stat.NymphDashDuration, 0.45f),
                    new StatModifier(Stat.NymphSwimSpeed, 0.18f),
                },
                RequiresUnlock = true,
                SourceSpecies = "Swift Minnow",
                SourceStage = PreyStage.Nymph,
            },
            new MutationDefinition
            {
                Id = TurboWingsId, Name = "Turbo Wings",
                Description = "Higher top speed and a wider catch basket.",
                Modifiers = new[]
                {
                    new StatModifier(Stat.FlySpeed, 0.22f),
                    new StatModifier(Stat.CatchRadius, 0.35f),
                },
                RequiresUnlock = true,
                SourceSpecies = "Speedy Horsefly",
                SourceStage = PreyStage.Adult,
            },
            new MutationDefinition
            {
                Id = LuminousSightId, Name = "Luminous Sight",
                Description = "Lock on from much further away, with stronger aim assist and more EP from every catch.",
                Modifiers = new[]
                {
                    new StatModifier(Stat.TargetRange, 0.7f),
                    new StatModifier(Stat.AimAssist, 0.5f),
                    new StatModifier(Stat.EvolutionPointsPerCatch, 0.25f),
                },
                RequiresUnlock = true,
                SourceSpecies = "Glowing Moth",
                SourceStage = PreyStage.Adult,
            },
        };

        public static int UnlockableCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < Mutations.Length; i++)
                    if (Mutations[i].RequiresUnlock) count++;
                return count;
            }
        }

        public static PartDefinition GetPart(BodyPart part) => Parts[(int)part];

        public static MutationDefinition GetMutation(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < Mutations.Length; i++)
                if (Mutations[i].Id == id) return Mutations[i];
            return null;
        }
    }

    /// <summary>
    /// The current lineage's combined bonuses. Gameplay scripts multiply their base values by
    /// <see cref="Get"/>, e.g. <c>swimSpeed * Traits.Get(Stat.NymphSwimSpeed)</c>.
    /// </summary>
    public static class Traits
    {
        /// <param name="situation">
        /// Conditions only the caller knows, such as <see cref="PartCondition.CommonPrey"/> for the current target. They are
        /// added to <see cref="GameSession.BuildConditions"/>, the world state every caller shares.
        /// </param>
        public static float Get(Stat stat, PartCondition situation = PartCondition.None)
        {
            if (!GameSession.Exists) return 1f;
            PartCondition state = GameSession.Instance.BuildConditions | situation;
            // The Arena is a level field: only the match build counts, not the marsh lineage's evolution.
            if (GameSession.Instance.InArena)
                return GameSession.Instance.LocalBuild.StatMultiplier(stat, state) * WeightScale(stat, state);
            LineageData lineage = GameSession.Instance.Lineage;
            float bonus = 0f;

            for (int i = 0; i < EvolutionCatalog.Parts.Length && i < lineage.PartTiers.Length; i++)
            {
                int tier = lineage.PartTiers[i];
                if (tier <= 0) continue;
                foreach (StatModifier mod in EvolutionCatalog.Parts[i].PerTier)
                    if (mod.Stat == stat) bonus += mod.Bonus * tier;
            }

            for (int m = 0; m < lineage.Mutations.Count; m++)
            {
                MutationDefinition mutation = EvolutionCatalog.GetMutation(lineage.Mutations[m]);
                if (mutation == null) continue;
                for (int i = 0; i < mutation.Modifiers.Length; i++)
                    if (mutation.Modifiers[i].Stat == stat) bonus += mutation.Modifiers[i].Bonus;
            }

            bonus += MidRunPerks.StatBonus(lineage, stat);
            // This life's hatch quirk (live marsh only), in the same additive layer as mutations and perks.
            bonus += HatchQuirk.StatBonus(GameSession.Instance.HatchQuirk, stat, state);

            // Never let stacked penalties reach zero or flip sign. The parts build is its own floored layer on top,
            // like the species base stats it includes.
            return Mathf.Max(0.2f, 1f + bonus) * GameSession.Instance.LocalBuild.StatMultiplier(stat, state) * WeightScale(stat, state);
        }

        /// <summary>Heavy parts (<see cref="Stat.Weight"/>) slow flight; nothing else reads weight directly.</summary>
        private static float WeightScale(Stat stat, PartCondition state) =>
            stat == Stat.FlySpeed
                ? PartsEvolutionRules.WeightSpeedScale(GameSession.Instance.LocalBuild.StatMultiplier(Stat.Weight, state))
                : 1f;

        /// <summary>
        /// How far birds can spot this player: lineage camouflage (<see cref="Stat.BirdDetect"/>) times how visible the
        /// parts build makes the bug (<see cref="Stat.Visibility"/>), combined by <see cref="PartsEvolutionRules.SpotRange"/>.
        /// </summary>
        public static float BirdSpotScale => PartsEvolutionRules.SpotRange(Get(Stat.BirdDetect), Get(Stat.Visibility));

        /// <summary>The adult's vitality scale from this life's <see cref="HatchQuirk"/>: 1 with none, and always 1 in the Arena.</summary>
        public static float VitalityScale => CurrentQuirk?.VitalityScale ?? 1f;

        /// <summary>How far this life senses things it does not target (Gene Pods), from its <see cref="HatchQuirk"/>.</summary>
        public static float SenseScale => CurrentQuirk?.SenseScale ?? 1f;

        private static HatchQuirk CurrentQuirk =>
            GameSession.Exists && !GameSession.Instance.InArena ? GameSession.Instance.HatchQuirk : null;

        public static bool HasHook(MutationHook hook)
        {
            if (hook == MutationHook.None || !GameSession.Exists || GameSession.Instance.InArena) return false;
            LineageData lineage = GameSession.Instance.Lineage;
            for (int i = 0; i < lineage.Mutations.Count; i++)
            {
                MutationDefinition mutation = EvolutionCatalog.GetMutation(lineage.Mutations[i]);
                if (mutation != null && (mutation.Hook & hook) != 0) return true;
            }
            return false;
        }

        public static int ShieldsPerStage
        {
            get
            {
                if (!GameSession.Exists || GameSession.Instance.InArena) return 0;
                int shields = 0;
                foreach (string id in GameSession.Instance.Lineage.Mutations)
                    shields += EvolutionCatalog.GetMutation(id)?.Shields ?? 0;
                // Reed Abdomen: survive the first predator hit each stage, through the same shield a mutation gives.
                if (GameSession.Instance.LocalBuild.HasAbility(PartAbility.PredatorShield)) shields++;
                return shields;
            }
        }
    }
}
