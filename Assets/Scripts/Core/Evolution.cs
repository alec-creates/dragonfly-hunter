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

    /// <summary>A body part tier an older save bought. Each tier applies <see cref="PerTier"/> again.</summary>
    public class PartDefinition
    {
        public StatModifier[] PerTier;
    }

    /// <summary>A mutation an older save picked between generations. None can be gained now.</summary>
    public class MutationDefinition
    {
        public string Id;
        public StatModifier[] Modifiers = Array.Empty<StatModifier>();
        /// <summary>Predator hits survived per life stage (nymph, adult).</summary>
        public int Shields;
        /// <summary>Build-defining behaviour, separate from the percentage modifiers.</summary>
        public MutationHook Hook;
    }

    /// <summary>
    /// What the body part tiers and mutations in an older lineage save do. A new lineage has none, so these only keep a
    /// saved lineage playing as it did.
    /// </summary>
    public static class EvolutionCatalog
    {
        /// <summary>Indexed like <see cref="LineageData.PartTiers"/>: eyes, wings, jaws, legs. The order is save data.</summary>
        public static readonly PartDefinition[] Parts =
        {
            new PartDefinition
            {
                PerTier = new[] { new StatModifier(Stat.TargetRange, 0.25f), new StatModifier(Stat.AimAssist, 0.3f) },
            },
            new PartDefinition
            {
                PerTier = new[] { new StatModifier(Stat.FlySpeed, 0.1f), new StatModifier(Stat.DartCooldown, -0.12f) },
            },
            new PartDefinition
            {
                PerTier = new[]
                {
                    new StatModifier(Stat.NymphStrikeReach, 0.2f),
                    new StatModifier(Stat.EvolutionPointsPerCatch, 0.2f),
                    new StatModifier(Stat.FoodPerFly, 0.2f),
                },
            },
            new PartDefinition
            {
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

        // Rare genes. The strings are the save keys.
        public const string ChitinPlatingId = "chitin_plating";
        public const string JetFinId = "jet_fin";
        public const string TurboWingsId = "turbo_wings";
        public const string LuminousSightId = "luminous_sight";

        public static readonly MutationDefinition[] Mutations =
        {
            new MutationDefinition
            {
                Id = "iridescent_wings",
                Modifiers = new[] { new StatModifier(Stat.BirdDetect, -0.3f) },
            },
            new MutationDefinition
            {
                Id = "camouflage",
                Modifiers = new[] { new StatModifier(Stat.FishSight, -0.3f) },
            },
            new MutationDefinition
            {
                Id = "streamlined",
                Modifiers = new[] { new StatModifier(Stat.NymphSwimSpeed, 0.15f) },
            },
            new MutationDefinition
            {
                Id = "hunters_instinct",
                Modifiers = new[] { new StatModifier(Stat.TargetRange, 0.3f) },
            },
            new MutationDefinition
            {
                Id = "hollow_veins",
                Modifiers = new[] { new StatModifier(Stat.DartCooldown, -0.25f) },
            },
            new MutationDefinition
            {
                Id = "big_appetite",
                Modifiers = new[] { new StatModifier(Stat.FoodPerFly, 0.5f) },
            },
            new MutationDefinition
            {
                Id = "quick_metabolism",
                Modifiers = new[] { new StatModifier(Stat.NymphGrowthPerCatch, 0.25f) },
            },
            new MutationDefinition
            {
                Id = "spiked_labium",
                Modifiers = new[] { new StatModifier(Stat.NymphStrikeReach, 0.25f) },
            },
            new MutationDefinition
            {
                Id = "thick_exoskeleton",
                Shields = 1,
            },
            new MutationDefinition
            {
                Id = "reed_ambush",
                Hook = MutationHook.ReedAmbush,
            },
            new MutationDefinition
            {
                Id = "molt_husk",
                Shields = 1,
                Hook = MutationHook.MoltHusk,
            },
            new MutationDefinition
            {
                Id = "hyper_metabolism",
                Modifiers = new[]
                {
                    new StatModifier(Stat.FlySpeed, 0.18f),
                    new StatModifier(Stat.DartCooldown, -0.2f),
                    new StatModifier(Stat.HungerDrain, 0.4f),
                },
            },
            new MutationDefinition
            {
                Id = "thermal_glide",
                Hook = MutationHook.ThermalGlide,
            },
            new MutationDefinition
            {
                Id = ChitinPlatingId,
                Modifiers = new[] { new StatModifier(Stat.NymphSwimSpeed, 0.12f) },
                Shields = 1,
            },
            new MutationDefinition
            {
                Id = JetFinId,
                Modifiers = new[]
                {
                    new StatModifier(Stat.NymphDashSpeed, 0.4f),
                    new StatModifier(Stat.NymphDashDuration, 0.45f),
                    new StatModifier(Stat.NymphSwimSpeed, 0.18f),
                },
            },
            new MutationDefinition
            {
                Id = TurboWingsId,
                Modifiers = new[]
                {
                    new StatModifier(Stat.FlySpeed, 0.22f),
                    new StatModifier(Stat.CatchRadius, 0.35f),
                },
            },
            new MutationDefinition
            {
                Id = LuminousSightId,
                Modifiers = new[]
                {
                    new StatModifier(Stat.TargetRange, 0.7f),
                    new StatModifier(Stat.AimAssist, 0.5f),
                    new StatModifier(Stat.EvolutionPointsPerCatch, 0.25f),
                },
            },
        };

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

            // This life's hatch quirk (live marsh only), in the same additive layer as mutations.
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
