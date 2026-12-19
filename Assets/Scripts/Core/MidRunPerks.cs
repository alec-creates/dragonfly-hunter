using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Temporary 1-of-3 perks offered mid-generation. They are not lineage mutations:
    /// instar perks last until the next hatch, emergence perks only while the adult scene is loaded.
    /// <see cref="Traits.Get"/> folds their stat bonuses in, so gameplay scripts do not need a second lookup.
    /// </summary>
    public static class MidRunPerks
    {
        public enum Slot { Instar, Emergence }

        public sealed class Definition
        {
            public string Id;
            public string Name;
            public string Description;
            public Slot Slot;
            public StatModifier[] Modifiers;
        }

        public static readonly Definition[] All =
        {
            new Definition
            {
                Id = "keen_labium", Name = "Keen Labium", Slot = Slot.Instar,
                Description = "This generation only. The nymph strike reaches 25% further, and the adult catch is 15% wider.",
                Modifiers = new[]
                {
                    new StatModifier(Stat.NymphStrikeReach, 0.25f),
                    new StatModifier(Stat.CatchRadius, 0.15f),
                },
            },
            new Definition
            {
                Id = "jet_muscles", Name = "Jet Muscles", Slot = Slot.Instar,
                Description = "This generation only. The nymph swims 15% faster and the adult flies 12% faster.",
                Modifiers = new[]
                {
                    new StatModifier(Stat.NymphSwimSpeed, 0.15f),
                    new StatModifier(Stat.FlySpeed, 0.12f),
                },
            },
            new Definition
            {
                Id = "wary_eyes", Name = "Wary Eyes", Slot = Slot.Instar,
                Description = "This generation only. Fish spot you from 25% closer and birds from 15% closer.",
                Modifiers = new[]
                {
                    new StatModifier(Stat.FishSight, -0.25f),
                    new StatModifier(Stat.BirdDetect, -0.15f),
                },
            },
            new Definition
            {
                Id = "long_glide", Name = "Long Glide", Slot = Slot.Emergence,
                Description = "This flight only. Dart recharges 20% faster and hunger drains 20% slower.",
                Modifiers = new[]
                {
                    new StatModifier(Stat.DartCooldown, -0.2f),
                    new StatModifier(Stat.HungerDrain, -0.2f),
                },
            },
            new Definition
            {
                Id = "snatch_basket", Name = "Snatch Basket", Slot = Slot.Emergence,
                Description = "This flight only. The catch basket is 30% wider and each fly fills 30% more of the food bar.",
                Modifiers = new[]
                {
                    new StatModifier(Stat.CatchRadius, 0.3f),
                    new StatModifier(Stat.FoodPerFly, 0.3f),
                },
            },
            new Definition
            {
                Id = "hawker_burst", Name = "Hawker Burst", Slot = Slot.Emergence,
                Description = "This flight only. Fly 15% faster and recharge the dart 10% sooner.",
                Modifiers = new[]
                {
                    new StatModifier(Stat.FlySpeed, 0.15f),
                    new StatModifier(Stat.DartCooldown, -0.1f),
                },
            },
        };

        public static Definition Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            for (int i = 0; i < All.Length; i++)
                if (All[i].Id == id) return All[i];
            return null;
        }

        /// <summary>Shuffles every perk of <paramref name="slot"/> into <paramref name="into"/>.</summary>
        public static void FillOffer(Slot slot, List<string> into) => FillOffer(slot, into, null);

        /// <summary>Same, shuffled by <paramref name="random"/> so tests can seed it (null uses Unity's random).</summary>
        public static void FillOffer(Slot slot, List<string> into, System.Random random)
        {
            into.Clear();
            for (int i = 0; i < All.Length; i++)
                if (All[i].Slot == slot) into.Add(All[i].Id);

            for (int i = into.Count - 1; i > 0; i--)
            {
                int j = random != null ? random.Next(i + 1) : Random.Range(0, i + 1);
                string swap = into[i];
                into[i] = into[j];
                into[j] = swap;
            }
        }

        /// <summary>Sum of temporary bonuses for one stat. Emergence perks apply only to the adult.</summary>
        public static float StatBonus(LineageData lineage, Stat stat) =>
            StatBonus(lineage, stat, GameSession.Exists && GameSession.Instance.InAdultStage);

        /// <summary>The same sum for a given stage, without asking the session which one the player is in.</summary>
        public static float StatBonus(LineageData lineage, Stat stat, bool adult)
        {
            if (lineage == null) return 0f;
            float bonus = Sum(lineage.InstarPerkId, stat);
            if (adult) bonus += Sum(lineage.EmergencePerkId, stat);
            return bonus;
        }

        private static float Sum(string id, Stat stat)
        {
            Definition perk = Get(id);
            if (perk == null) return 0f;
            float bonus = 0f;
            for (int i = 0; i < perk.Modifiers.Length; i++)
                if (perk.Modifiers[i].Stat == stat) bonus += perk.Modifiers[i].Bonus;
            return bonus;
        }
    }
}
