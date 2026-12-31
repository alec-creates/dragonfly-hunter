using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// A small genetic quirk rolled at every hatch in the live marsh while <see cref="Enabled"/> is on: one of <see cref="All"/>, each a tight trade-off
    /// (a 10 to 15 percent swing) or a modest utility perk, so no life is a copy of the last and none is broken. It lasts
    /// that one life: <see cref="GameSession.HatchQuirk"/> holds it, <see cref="Traits.Get"/> folds its stat modifiers in,
    /// and <see cref="Traits.VitalityScale"/> / <see cref="Traits.SenseScale"/> carry the two effects that are not stats.
    /// The Arena ignores it. Online the owner sends its <see cref="IndexOf"/> with the adult spawn request so the host
    /// hatches the bug's vitality to match. Data and maths only.
    /// </summary>
    public sealed class HatchQuirk
    {
        /// <summary>
        /// Off, the shipped setting: no hatch rolls a quirk, and one named on the wire reads as none, so there is no badge
        /// and no effect on any stat. The host's setting decides for the bugs it spawns.
        /// </summary>
        public static bool Enabled { get; set; }

        public string Id { get; }
        public string Name { get; }
        /// <summary>One short line for the HUD badge, such as "+12% speed  -10% vitality".</summary>
        public string Description { get; }
        /// <summary>Added to <see cref="Traits.Get"/>'s bonus, each only in its situation (<see cref="PartCondition.None"/> is always).</summary>
        public SituationalModifier[] Modifiers { get; }
        /// <summary>Multiplies the adult's hatch and maximum vitality.</summary>
        public float VitalityScale { get; }
        /// <summary>Multiplies how far the bug senses things it does not target, such as the reach to pick up a Gene Pod.</summary>
        public float SenseScale { get; }

        private HatchQuirk(string id, string name, string description, float vitalityScale, float senseScale, params SituationalModifier[] modifiers)
        {
            Id = id;
            Name = name;
            Description = description;
            VitalityScale = vitalityScale;
            SenseScale = senseScale;
            Modifiers = modifiers ?? Array.Empty<SituationalModifier>();
        }

        public static readonly HatchQuirk HyperMetabolic = new HatchQuirk("hyper_metabolic", "Hyper-Metabolic", "+12% speed   -10% vitality",
            0.90f, 1f, Always(Stat.NymphSwimSpeed, 0.12f), Always(Stat.FlySpeed, 0.12f));

        public static readonly HatchQuirk ChitinDense = new HatchQuirk("chitin_dense", "Chitin-Dense", "+15% vitality   -8% speed",
            1.15f, 1f, Always(Stat.NymphSwimSpeed, -0.08f), Always(Stat.FlySpeed, -0.08f));

        public static readonly HatchQuirk KeenScent = new HatchQuirk("keen_scent", "Keen Scent", "+30% prey and Gene Pod detection range",
            1f, 1.30f, Always(Stat.TargetRange, 0.30f));

        public static readonly HatchQuirk AmbushBorn = new HatchQuirk("ambush_born", "Ambush-Born", "20% harder to spot while holding still",
            1f, 1f, new SituationalModifier(PartCondition.Still, Stat.Visibility, -0.20f));

        public static readonly HatchQuirk Voracious = new HatchQuirk("voracious", "Voracious", "+20% growth and hunger recovery",
            1f, 1f, Always(Stat.NymphGrowthPerCatch, 0.20f), Always(Stat.FoodPerFly, 0.20f));

        /// <summary>Every quirk a hatch can roll, equally likely. The order is the network index: append, never reorder.</summary>
        public static readonly HatchQuirk[] All = { HyperMetabolic, ChitinDense, KeenScent, AmbushBorn, Voracious };

        /// <summary>One quirk from <paramref name="random"/>, or null while quirks are off. The same seed always rolls the same quirk.</summary>
        public static HatchQuirk Roll(Random random)
        {
            if (random == null) throw new ArgumentNullException(nameof(random));
            return Enabled ? All[random.Next(All.Length)] : null;
        }

        /// <summary>The quirk at <paramref name="index"/> in <see cref="All"/>, or null for anything else (no quirk, a bad index from the wire, or quirks off).</summary>
        public static HatchQuirk At(int index) => Enabled && index >= 0 && index < All.Length ? All[index] : null;

        /// <summary><paramref name="quirk"/>'s place in <see cref="All"/>, or -1 for none.</summary>
        public static int IndexOf(HatchQuirk quirk) => quirk == null ? -1 : Array.IndexOf(All, quirk);

        public static HatchQuirk Get(string id)
        {
            for (int i = 0; i < All.Length; i++)
                if (All[i].Id == id) return All[i];
            return null;
        }

        /// <summary>The bonus <paramref name="quirk"/> adds to <paramref name="stat"/> in <paramref name="state"/>; 0 for no quirk.</summary>
        public static float StatBonus(HatchQuirk quirk, Stat stat, PartCondition state)
        {
            if (quirk == null) return 0f;
            float bonus = 0f;
            for (int i = 0; i < quirk.Modifiers.Length; i++)
            {
                SituationalModifier mod = quirk.Modifiers[i];
                if (mod.Stat == stat && mod.AppliesIn(state)) bonus += mod.Bonus;
            }
            return bonus;
        }

        /// <summary>The HUD badge's text, such as "HATCH QUIRK · Hyper-Metabolic".</summary>
        public string BadgeTitle => "HATCH QUIRK \u00B7 " + Name;

        private static SituationalModifier Always(Stat stat, float bonus) => new SituationalModifier(PartCondition.None, stat, bonus);
    }
}
