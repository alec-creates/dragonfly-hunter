using System.Collections.Generic;
using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// The slot screen that follows Species Select: one part per slot (Wings, Mouth, Forelegs, Eyes, Abdomen, Coloration)
    /// before the bug spawns. Slots are listed on the left with the part each holds; the right shows the choices for the
    /// selected slot, each with a colour swatch of its look, its look in words, and its ability and trade-off in one line.
    /// The header keeps the complexity budget (x/6) and foreign-part count (x/2). Locked parts are greyed with the level
    /// that unlocks them ("Moth Lv 2"); a part that would break the budget or the foreign cap is greyed with the reason.
    /// It opens on the lineage's last build for the species. Plain C#: <see cref="LineageSpeciesPicker"/> owns one.
    /// </summary>
    public sealed class PartSlotPanel
    {
        public enum Result { None, Back, Spawn }

        private const float PanelWidth = 1240f;
        private const float SlotWidth = 300f;
        private const float RowHeight = 76f;

        private static readonly string[] SlotNames = { "Wings", "Mouth", "Forelegs", "Eyes", "Abdomen / tail", "Coloration" };

        private readonly string[] chosen = new string[PartCatalog.SlotCount];
        private readonly List<CatalogPart> options = new List<CatalogPart>();
        private readonly List<string> ids = new List<string>(PartCatalog.SlotCount);
        private SpeciesId species;
        private int slot;

        public SpeciesId Species => species;

        /// <summary>The ids picked, in slot order, for <see cref="GameSession.ChooseBuild"/>.</summary>
        public IReadOnlyList<string> Chosen
        {
            get
            {
                ids.Clear();
                ids.AddRange(chosen);
                return ids;
            }
        }

        /// <summary>Starts on <paramref name="lastBuild"/>: the lineage's last build for its species, already checked.</summary>
        public void Open(PartBuild lastBuild)
        {
            species = lastBuild.Species;
            for (int i = 0; i < chosen.Length; i++) chosen[i] = lastBuild.PartAt((PartSlot)i).Id;
            slot = 0;
        }

        /// <summary>Draws the screen. Returns <see cref="Result.Spawn"/> or <see cref="Result.Back"/> on the frame one is picked.</summary>
        public Result Draw(UiNav nav, PartsEvolutionService parts)
        {
            Result result = Result.None;
            float width = Mathf.Min(UiTheme.S(PanelWidth), Screen.width - UiTheme.S(40f));
            float rowHeight = UiTheme.S(RowHeight);
            float height = UiTheme.S(96f) + Mathf.Max(SlotNames.Length * UiTheme.S(64f), 7 * rowHeight) + UiTheme.S(96f);
            var panel = new Rect((Screen.width - width) * 0.5f, Mathf.Max(UiTheme.S(20f), (Screen.height - height) * 0.5f), width, height);
            UiWidgets.Panel(panel);

            float pad = UiTheme.S(28f);
            float x = panel.x + pad;
            float y = panel.y + pad;
            SpeciesDefinition definition = SpeciesCatalog.Get(species);
            GUI.Label(new Rect(x, y, width, UiTheme.S(40f)), "Build your " + (definition != null ? definition.Name : species.ToString()), UiTheme.Heading);
            Budget(out int complexity, out int foreign, -1, null);
            string meter = "Complexity  " + complexity + "/" + PartsEvolutionRules.ComplexityBudget +
                           "      Foreign parts  " + foreign + "/" + PartsEvolutionRules.MaxForeignParts;
            UiTheme.Label(new Rect(x, y + UiTheme.S(8f), width - pad * 2f, UiTheme.S(30f)), meter, UiTheme.BodyRight, UiTheme.Muted);
            y += UiTheme.S(62f);
            UiTheme.Divider(x, y, width - pad * 2f);
            y += UiTheme.S(18f);

            nav.BeginPass();
            float slotWidth = UiTheme.S(SlotWidth);
            for (int i = 0; i < SlotNames.Length; i++)
                if (SlotRow(nav, new Rect(x, y + i * UiTheme.S(64f), slotWidth, UiTheme.S(58f)), i)) slot = i;

            float listX = x + slotWidth + UiTheme.S(24f);
            float listWidth = panel.xMax - pad - listX;
            CollectOptions((PartSlot)slot);
            for (int i = 0; i < options.Count; i++)
                OptionRow(nav, new Rect(listX, y + i * rowHeight, listWidth, rowHeight - UiTheme.S(6f)), options[i], parts);

            float buttonHeight = UiTheme.S(48f);
            float buttonWidth = UiTheme.S(200f);
            float by = panel.yMax - pad - buttonHeight;
            if (UiWidgets.Button(nav, new Rect(x, by, buttonWidth, buttonHeight), "Reset to Default")) Reset();
            if (UiWidgets.Button(nav, new Rect(panel.xMax - pad - buttonWidth * 2f - UiTheme.S(12f), by, buttonWidth, buttonHeight), "Back"))
                result = Result.Back;
            if (UiWidgets.Button(nav, new Rect(panel.xMax - pad - buttonWidth, by, buttonWidth, buttonHeight), "Spawn", true, true))
                result = Result.Spawn;
            nav.EndPass();
            return result;
        }

        private bool SlotRow(UiNav nav, Rect rect, int index)
        {
            int id = nav.Item(rect);
            bool selected = index == slot;
            bool focused = nav.IsFocused(id);
            UiTheme.Fill(rect, selected ? UiTheme.Raised : focused ? UiTheme.Hover : new Color(0f, 0f, 0f, 0f), UiTheme.S(8f),
                selected ? UiTheme.LineStrong : UiTheme.Line);
            if (selected)
                UiTheme.Fill(new Rect(rect.x, rect.y + rect.height * 0.25f, UiTheme.S(3f), rect.height * 0.5f), UiTheme.Accent, UiTheme.S(1.5f));
            CatalogPart part = PartCatalog.Get(chosen[index]);
            float inner = UiTheme.S(18f);
            GUI.Label(new Rect(rect.x + inner, rect.y + UiTheme.S(8f), rect.width - inner, UiTheme.S(18f)), SlotNames[index].ToUpperInvariant(), UiTheme.Eyebrow);
            UiTheme.Label(new Rect(rect.x + inner, rect.y + UiTheme.S(26f), rect.width - inner * 2f, UiTheme.S(26f)),
                part != null ? part.Name : "", UiTheme.Body, UiTheme.Text);
            // Right jumps to the slot's choices, which are registered straight after the slot rows.
            if (nav.Horizontal(id) > 0) nav.SetFocus(SlotNames.Length);
            bool picked = Clicked(nav, id, rect);
            // Moving focus onto a slot shows its choices, so the keyboard can browse without pressing Enter.
            return picked || (focused && !selected && Event.current.type == EventType.Repaint);
        }

        private void OptionRow(UiNav nav, Rect rect, CatalogPart part, PartsEvolutionService parts)
        {
            int id = nav.Item(rect);
            bool equipped = chosen[(int)part.Slot] == part.Id;
            string blocked = Blocked(part, parts);
            bool usable = blocked == null;
            bool focused = nav.IsFocused(id);
            UiTheme.Fill(rect, equipped ? UiTheme.Raised : focused && usable ? UiTheme.Hover : new Color(0f, 0f, 0f, 0f), UiTheme.S(8f),
                equipped ? UiTheme.Accent : focused ? UiTheme.LineStrong : UiTheme.Line);

            Color text = usable ? UiTheme.Text : UiTheme.Faint;
            Color muted = usable ? UiTheme.Muted : UiTheme.Faint;
            float inner = UiTheme.S(16f);
            float swatch = UiTheme.S(34f);
            PartLookStyle look = PartLookStyles.For(part.LookId);
            var swatchRect = new Rect(rect.x + inner, rect.y + (rect.height - swatch) * 0.5f, swatch, swatch);
            UiTheme.Fill(swatchRect, usable ? look.Color : Color.Lerp(look.Color, UiTheme.PanelSolid, 0.6f), swatch * 0.5f, UiTheme.LineStrong);
            UiTheme.Fill(new Rect(swatchRect.center.x - swatch * 0.18f, swatchRect.center.y - swatch * 0.18f, swatch * 0.36f, swatch * 0.36f),
                usable ? look.Accent : UiTheme.Faint, swatch * 0.18f);

            float tx = swatchRect.xMax + inner;
            float tw = rect.xMax - tx - inner;
            string tag = Tag(part, blocked);
            float tagWidth = UiTheme.Width(UiTheme.SmallRight, tag) + UiTheme.S(4f);
            string name = part.Name + (part.IsForeignOn(species) ? "   \u00b7   " + SpeciesName(part.SourceSpecies) + " part" : "");
            UiTheme.Label(new Rect(tx, rect.y + UiTheme.S(8f), tw - tagWidth, UiTheme.S(24f)), name, UiTheme.Body, text);
            UiTheme.Label(new Rect(tx, rect.y + UiTheme.S(8f), tw, UiTheme.S(24f)), tag, UiTheme.SmallRight,
                equipped ? UiTheme.Accent : blocked != null ? UiTheme.Danger : UiTheme.Muted);
            UiTheme.Label(new Rect(tx, rect.y + UiTheme.S(31f), tw, UiTheme.S(20f)), part.Look, UiTheme.Small, muted);
            UiTheme.Label(new Rect(tx, rect.y + UiTheme.S(50f), tw, UiTheme.S(20f)),
                "+ " + part.AbilitySummary + "      \u2013 " + part.TradeOffSummary, UiTheme.Small, text);

            // Left goes back to the slot list.
            if (nav.Horizontal(id) < 0) nav.SetFocus(slot);
            if (Clicked(nav, id, rect) && usable) chosen[(int)part.Slot] = part.Id;
        }

        private static bool Clicked(UiNav nav, int id, Rect rect)
        {
            if (nav.Submitted(id)) return true;
            Event e = Event.current;
            if (e.type != EventType.MouseDown || e.button != 0 || !rect.Contains(e.mousePosition)) return false;
            nav.SetFocus(id);
            e.Use();
            return true;
        }

        private static string Tag(CatalogPart part, string blocked)
        {
            if (blocked != null) return blocked;
            string cost = part.Complexity > 0 ? "Cx " + part.Complexity : "Cx 0";
            return part.IsDefault ? "Default   " + cost : cost;
        }

        /// <summary>Why <paramref name="part"/> cannot go on now, or null when it can.</summary>
        private string Blocked(CatalogPart part, PartsEvolutionService parts)
        {
            if (!part.FitsSpecies(species)) return "Does not fit";
            if (!parts.CanUse(species, part)) return SpeciesName(part.SourceSpecies) + " Lv " + part.UnlockLevel;
            if (chosen[(int)part.Slot] == part.Id) return null;
            Budget(out int complexity, out int foreign, (int)part.Slot, part);
            if (complexity > PartsEvolutionRules.ComplexityBudget) return "Over budget";
            if (foreign > PartsEvolutionRules.MaxForeignParts) return PartsEvolutionRules.MaxForeignParts + " foreign parts max";
            return null;
        }

        /// <summary>Totals for the build as chosen, or with <paramref name="swap"/> in <paramref name="swapSlot"/>.</summary>
        private void Budget(out int complexity, out int foreign, int swapSlot, CatalogPart swap)
        {
            complexity = 0;
            foreign = 0;
            for (int i = 0; i < chosen.Length; i++)
            {
                CatalogPart part = i == swapSlot ? swap : PartCatalog.Get(chosen[i]);
                if (part == null) continue;
                complexity += part.ComplexityOn(species);
                if (part.IsForeignOn(species)) foreign++;
            }
        }

        /// <summary>The slot's parts: this species' own first (default, then by level), then other species'.</summary>
        private void CollectOptions(PartSlot target)
        {
            options.Clear();
            for (int pass = 0; pass < 2; pass++)
            for (int i = 0; i < PartCatalog.All.Length; i++)
            {
                CatalogPart part = PartCatalog.All[i];
                if (part.Slot != target || (part.SourceSpecies == species) != (pass == 0)) continue;
                options.Add(part);
            }
        }

        private void Reset()
        {
            for (int i = 0; i < chosen.Length; i++) chosen[i] = PartCatalog.GetDefault(species, (PartSlot)i).Id;
        }

        private static string SpeciesName(SpeciesId id)
        {
            SpeciesDefinition definition = SpeciesCatalog.Get(id);
            return definition != null ? definition.Name : id.ToString();
        }
    }
}
