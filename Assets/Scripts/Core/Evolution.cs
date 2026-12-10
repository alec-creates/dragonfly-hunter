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
    }

    public enum BodyPart { Eyes, Wings, Jaws, Legs }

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

    /// <summary>A random trait offered between generations. One of three is picked each time.</summary>
    public class MutationDefinition
    {
        public string Id;
        public string Name;
        public string Description;
        public StatModifier[] Modifiers = Array.Empty<StatModifier>();
        /// <summary>Predator hits survived per life stage (nymph, adult).</summary>
        public int Shields;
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
        };

        public static PartDefinition GetPart(BodyPart part) => Parts[(int)part];

        public static MutationDefinition GetMutation(string id) => Array.Find(Mutations, m => m.Id == id);
    }

    /// <summary>
    /// The current lineage's combined bonuses. Gameplay scripts multiply their base values by
    /// <see cref="Get"/>, e.g. <c>swimSpeed * Traits.Get(Stat.NymphSwimSpeed)</c>.
    /// </summary>
    public static class Traits
    {
        public static float Get(Stat stat)
        {
            if (!GameSession.Exists) return 1f;
            LineageData lineage = GameSession.Instance.Lineage;
            float bonus = 0f;

            for (int i = 0; i < EvolutionCatalog.Parts.Length && i < lineage.PartTiers.Length; i++)
            {
                int tier = lineage.PartTiers[i];
                if (tier <= 0) continue;
                foreach (StatModifier mod in EvolutionCatalog.Parts[i].PerTier)
                    if (mod.Stat == stat) bonus += mod.Bonus * tier;
            }

            foreach (string id in lineage.Mutations)
            {
                MutationDefinition mutation = EvolutionCatalog.GetMutation(id);
                if (mutation == null) continue;
                foreach (StatModifier mod in mutation.Modifiers)
                    if (mod.Stat == stat) bonus += mod.Bonus;
            }

            // Never let stacked penalties reach zero or flip sign.
            return Mathf.Max(0.2f, 1f + bonus);
        }

        public static int ShieldsPerStage
        {
            get
            {
                if (!GameSession.Exists) return 0;
                int shields = 0;
                foreach (string id in GameSession.Instance.Lineage.Mutations)
                    shields += EvolutionCatalog.GetMutation(id)?.Shields ?? 0;
                return shields;
            }
        }
    }
}
