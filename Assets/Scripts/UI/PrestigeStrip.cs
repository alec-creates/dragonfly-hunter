using System;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// The bloodline's rows on the hatch page: the species' morphs (locked ones greyed) and, once any morph is unlocked,
    /// the one active instinct. Picks apply and save at once, so hatching stays one more click. Takes no space for a species
    /// without morphs. Plain C#: <see cref="HatchPanel"/> owns one.
    /// </summary>
    public sealed class PrestigeStrip
    {
        private const float RowHeight = 46f;
        private const float HintHeight = 26f;
        private const float LabelShare = 0.14f;
        private static readonly string[] instinctNames = Array.ConvertAll(InstinctCatalog.All, InstinctCatalog.NameOf);

        private MorphDefinition[] morphs = Array.Empty<MorphDefinition>();
        private string[] morphNames = Array.Empty<string>();
        private bool[] morphLocks = Array.Empty<bool>();
        private SpeciesId species;
        private bool showsInstincts;
        private string lockedHint = "";

        /// <summary>Height at the current UI scale; 0 when there is nothing to show.</summary>
        public float Height =>
            UiTheme.S(RowCount * (RowHeight + HintHeight));

        /// <summary>How many focusable rows <see cref="Draw"/> registers.</summary>
        public int RowCount => morphs.Length == 0 ? 0 : showsInstincts ? 2 : 1;

        /// <summary>Reads what <paramref name="forSpecies"/> has unlocked. Unlocks never change while the page is open.</summary>
        public void Open(SpeciesId forSpecies, BloodlineProgress bloodline)
        {
            species = forSpecies;
            morphs = MorphCatalog.For(species);
            showsInstincts = bloodline.InstinctsUnlocked;
            morphNames = new string[morphs.Length + 1];
            morphLocks = new bool[morphs.Length + 1];
            morphNames[0] = "Default";
            for (int i = 0; i < morphs.Length; i++)
            {
                morphNames[i + 1] = morphs[i].Name;
                morphLocks[i + 1] = !bloodline.IsUnlocked(morphs[i].Id);
            }
            MorphDefinition next = bloodline.NextMorph(species);
            string count = bloodline.BloodlineCount > 0 ? "Bloodline " + bloodline.BloodlineCount + ".  " : "";
            lockedHint = count + (next != null
                ? next.Name + ": Reach Apex Elder, then " + ApexGoal(species) + "."
                : "Every morph unlocked.");
        }

        /// <summary>Draws the rows from the top of <paramref name="area"/>. Returns true when a pick changed and should be saved.</summary>
        public bool Draw(UiNav nav, Rect area, BloodlineProgress bloodline)
        {
            if (morphs.Length == 0) return false;
            bool changed = false;
            var row = new Rect(area.x, area.y, area.width, UiTheme.S(RowHeight));

            int worn = Array.IndexOf(morphs, bloodline.WornMorph(species)) + 1;
            int picked = UiWidgets.Choice(nav, row, "Morph", morphNames, worn, morphLocks, LabelShare);
            if (picked != worn) changed = bloodline.TryWear(species, picked == 0 ? MorphCatalog.DefaultId : morphs[picked - 1].Id);
            Hint(row, worn > 0 ? "Recolors your bug. Every morph plays the same." : lockedHint);
            if (!showsInstincts) return changed;

            row.y += UiTheme.S(RowHeight + HintHeight);
            int active = Array.IndexOf(InstinctCatalog.All, bloodline.ActiveInstinct);
            int instinct = UiWidgets.Choice(nav, row, "Instinct", instinctNames, active, null, LabelShare);
            if (instinct != active) changed |= bloodline.TryPickInstinct(InstinctCatalog.All[instinct]);
            Hint(row, InstinctCatalog.DescriptionOf(bloodline.ActiveInstinct));
            return changed;
        }

        // Only the dragonfly lays eggs; every other bug finishes at the apex territory.
        private static string ApexGoal(SpeciesId species) =>
            species == SpeciesId.Dragonfly ? "lay eggs or defend the marsh center" : "defend the marsh center";

        private static void Hint(Rect row, string text) =>
            UiTheme.Label(new Rect(row.x + UiTheme.S(16f), row.yMax, row.width - UiTheme.S(32f), UiTheme.S(20f)), text, UiTheme.Small, UiTheme.Faint);
    }
}
