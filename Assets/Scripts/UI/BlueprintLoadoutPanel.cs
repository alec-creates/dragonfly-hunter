using System;
using System.Collections.Generic;
using System.Text;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// The loadout page that follows the species cards: the species' default model plus every saved Creature Editor build
    /// of that species (<see cref="BlueprintRunLoadout.Options"/>), as cards showing the parts each plays with. Clicking a
    /// card is the second click: it becomes the run loadout (remembered per species) and the bug hatches. The build the
    /// species hatched with last is marked and focused first. Below the cards sit the species'
    /// morphs and the instinct (<see cref="PrestigeStrip"/>); then Back returns to the species cards
    /// and Choose Parts opens the slot screen on the default model. Plain C#: <see cref="LineageSpeciesPicker"/> owns one.
    /// </summary>
    public sealed class BlueprintLoadoutPanel
    {
        public enum Result { None, Back, Hatch, ChooseParts }

        private const float PanelWidth = 1120f;
        private const float CardHeight = 132f;
        private const float CardGap = 14f;
        private const int Columns = 3;
        private const int VisibleRows = 3;

        private readonly StringBuilder text = new StringBuilder(128);
        private readonly PrestigeStrip prestige = new PrestigeStrip();
        private List<BlueprintLoadoutOption> options = new List<BlueprintLoadoutOption>();
        private SpeciesId species;
        private string selectedKey = "";
        private string pickedKey = "";
        private Vector2 scroll;

        public SpeciesId Species => species;

        /// <summary>The key of the card clicked on the frame <see cref="Draw"/> returned <see cref="Result.Hatch"/> (empty for the default model).</summary>
        public string PickedKey => pickedKey;

        /// <summary>
        /// Lists <paramref name="choices"/> for <paramref name="forSpecies"/>; <paramref name="lastKey"/> is the build it
        /// hatched with last, and <paramref name="bloodline"/> has the morphs and instinct offered below the cards.
        /// </summary>
        public void Open(SpeciesId forSpecies, List<BlueprintLoadoutOption> choices, string lastKey, BloodlineProgress bloodline)
        {
            prestige.Open(forSpecies, bloodline);
            species = forSpecies;
            options = choices ?? new List<BlueprintLoadoutOption>();
            selectedKey = lastKey ?? "";
            pickedKey = "";
            scroll = Vector2.zero;
        }

        /// <summary>Index of the card to focus first: the build picked last, or the default model.</summary>
        public int FirstFocus
        {
            get
            {
                for (int i = 0; i < options.Count; i++)
                    if (options[i].Key == selectedKey) return i;
                return 0;
            }
        }

        /// <summary>
        /// Draws the page. Returns what was picked on the frame it was picked. A changed morph or instinct goes into
        /// <paramref name="bloodline"/> at once and is saved through <paramref name="saveBloodline"/>.
        /// </summary>
        public Result Draw(UiNav nav, BloodlineProgress bloodline, Action saveBloodline)
        {
            Result result = Result.None;
            float width = Mathf.Min(UiTheme.S(PanelWidth), Screen.width - UiTheme.S(40f));
            float pad = UiTheme.S(28f);
            float gap = UiTheme.S(CardGap);
            float cardHeight = UiTheme.S(CardHeight);
            int rows = Mathf.Max(1, (options.Count + Columns - 1) / Columns);
            float listHeight = Mathf.Min(rows, VisibleRows) * (cardHeight + gap) - gap;
            float height = pad + UiTheme.S(84f) + listHeight + UiTheme.S(24f) + prestige.Height + UiTheme.S(48f) + pad;
            var panel = new Rect((Screen.width - width) * 0.5f, Mathf.Max(UiTheme.S(20f), (Screen.height - height) * 0.5f), width, height);
            UiWidgets.Panel(panel);

            float x = panel.x + pad;
            float y = panel.y + pad;
            float inner = width - pad * 2f;
            SpeciesDefinition definition = SpeciesCatalog.Get(species);
            GUI.Label(new Rect(x, y, inner, UiTheme.S(40f)), "Hatch as your " + (definition != null ? definition.Name : species.ToString()), UiTheme.Heading);
            UiTheme.Label(new Rect(x, y + UiTheme.S(42f), inner, UiTheme.S(22f)),
                "Pick a loadout. Saved creatures are never changed or lost when you die.", UiTheme.Small, UiTheme.Muted);
            y += UiTheme.S(84f);

            nav.BeginPass();
            float cardWidth = (inner - gap * (Columns - 1)) / Columns;
            float contentHeight = rows * (cardHeight + gap) - gap;
            var view = new Rect(x, y, inner, listHeight);
            bool scrolls = contentHeight > listHeight + 0.5f;
            if (scrolls) scroll = GUI.BeginScrollView(view, scroll, new Rect(0f, 0f, inner - UiTheme.S(16f), contentHeight));
            float ox = scrolls ? 0f : x;
            float oy = scrolls ? 0f : y;
            if (scrolls) cardWidth = (inner - UiTheme.S(16f) - gap * (Columns - 1)) / Columns;
            for (int i = 0; i < options.Count; i++)
            {
                var card = new Rect(ox + (i % Columns) * (cardWidth + gap), oy + (i / Columns) * (cardHeight + gap), cardWidth, cardHeight);
                if (!Card(nav, card, i)) continue;
                pickedKey = options[i].Key;
                result = Result.Hatch;
            }
            if (scrolls) GUI.EndScrollView();
            if (prestige.Draw(nav, new Rect(x, y + listHeight + UiTheme.S(14f), inner, prestige.Height), bloodline)) saveBloodline();

            float buttonHeight = UiTheme.S(48f);
            float buttonWidth = UiTheme.S(200f);
            float by = panel.yMax - pad - buttonHeight;
            if (UiWidgets.Button(nav, new Rect(x, by, buttonWidth, buttonHeight), "Back")) result = Result.Back;
            if (UiWidgets.Button(nav, new Rect(panel.xMax - pad - buttonWidth * 2f - UiTheme.S(12f), by, buttonWidth, buttonHeight), "Choose Parts"))
                result = Result.ChooseParts;
            nav.EndPass();
            return result;
        }

        private bool Card(UiNav nav, Rect rect, int index)
        {
            BlueprintLoadoutOption option = options[index];
            int id = nav.Item(rect);
            bool focused = nav.IsFocused(id);
            bool last = option.Key == selectedKey;
            UiTheme.Fill(rect, focused ? UiTheme.Hover : UiTheme.Raised, UiTheme.S(10f), last ? UiTheme.Accent : focused ? UiTheme.LineStrong : UiTheme.Line);

            float pad = UiTheme.S(16f);
            float w = rect.width - pad * 2f;
            float x = rect.x + pad;
            GUI.Label(new Rect(x, rect.y + UiTheme.S(12f), w, UiTheme.S(18f)),
                option.IsDefault ? "SPECIES MODEL" : option.PartCount + " PARTS PLACED", UiTheme.Eyebrow);
            if (last)
                UiTheme.Label(new Rect(x, rect.y + UiTheme.S(10f), w, UiTheme.S(20f)), "Last picked", UiTheme.SmallRight, UiTheme.Accent);
            UiTheme.Label(new Rect(x, rect.y + UiTheme.S(32f), w, UiTheme.S(28f)), option.Name, UiTheme.Subheading, UiTheme.Text);
            UiTheme.Label(new Rect(x, rect.y + UiTheme.S(66f), w, UiTheme.S(40f)), Summary(option.Build), UiTheme.Small, UiTheme.Muted);
            if (option.Build != null)
                UiTheme.Label(new Rect(x, rect.yMax - UiTheme.S(28f), w, UiTheme.S(20f)),
                    "Complexity " + option.Build.TotalComplexity + "/" + PartsEvolutionRules.ComplexityBudget, UiTheme.Small, UiTheme.Faint);

            // Left and right walk between neighbouring cards.
            int side = nav.Horizontal(id);
            if (side != 0) nav.SetFocus(Mathf.Clamp(id + side, 0, options.Count - 1));
            if (nav.Submitted(id)) return true;
            Event e = Event.current;
            if (e.type != EventType.MouseDown || e.button != 0 || !rect.Contains(e.mousePosition)) return false;
            nav.SetFocus(id);
            e.Use();
            return true;
        }

        /// <summary>The parts that differ from the species defaults, or a note that it plays with the defaults.</summary>
        private string Summary(PartBuild build)
        {
            if (build == null) return "";
            text.Clear();
            for (int i = 0; i < PartCatalog.SlotCount; i++)
            {
                CatalogPart part = build.PartAt((PartSlot)i);
                if (part == null || (part.IsDefault && part.SourceSpecies == species)) continue;
                if (text.Length > 0) text.Append("  \u00b7  ");
                text.Append(part.Name);
            }
            return text.Length > 0 ? text.ToString() : "Species default parts";
        }
    }
}
