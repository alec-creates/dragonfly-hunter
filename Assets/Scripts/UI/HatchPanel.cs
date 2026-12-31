using System;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// The page between picking a species card and hatching: the bloodline's morphs and instinct (<see cref="PrestigeStrip"/>),
    /// then Back and Hatch. Hatch is focused first, so keeping the last look is one more press.
    /// Plain C#: <see cref="LineageSpeciesPicker"/> owns one.
    /// </summary>
    public sealed class HatchPanel
    {
        public enum Result { None, Back, Hatch }

        private const float PanelWidth = 860f;
        private const float ButtonWidth = 200f;
        private const float ButtonHeight = 48f;

        private readonly PrestigeStrip prestige = new PrestigeStrip();
        private string title = "";
        private string summary = "";

        /// <summary>The species that hatches.</summary>
        public SpeciesId Species { get; private set; }

        /// <summary>The Hatch button's focus index: after the prestige rows and Back.</summary>
        public int FirstFocus => prestige.RowCount + 1;

        public void Open(SpeciesId species, BloodlineProgress bloodline)
        {
            Species = species;
            SpeciesDefinition definition = SpeciesCatalog.Get(species);
            title = "Hatch as your " + definition.Name;
            summary = definition.Summary;
            prestige.Open(species, bloodline);
        }

        /// <summary>
        /// Draws the page. Returns the button pressed on the frame it was pressed. A changed morph or instinct goes into
        /// <paramref name="bloodline"/> at once and is saved through <paramref name="saveBloodline"/>.
        /// </summary>
        public Result Draw(UiNav nav, BloodlineProgress bloodline, Action saveBloodline)
        {
            Result result = Result.None;
            float pad = UiTheme.S(28f);
            float width = Mathf.Min(UiTheme.S(PanelWidth), Screen.width - UiTheme.S(40f));
            float header = UiTheme.S(92f);
            float buttonHeight = UiTheme.S(ButtonHeight);
            float buttonWidth = UiTheme.S(ButtonWidth);
            float height = pad * 2f + header + prestige.Height + UiTheme.S(20f) + buttonHeight;
            var panel = new Rect((Screen.width - width) * 0.5f, Mathf.Max(UiTheme.S(20f), (Screen.height - height) * 0.5f), width, height);
            UiWidgets.Panel(panel);

            float x = panel.x + pad;
            float y = panel.y + pad;
            float inner = width - pad * 2f;
            GUI.Label(new Rect(x, y, inner, UiTheme.S(40f)), title, UiTheme.Heading);
            GUI.Label(new Rect(x, y + UiTheme.S(44f), inner, UiTheme.S(24f)), summary, UiTheme.Muted16);

            nav.BeginPass();
            if (prestige.Draw(nav, new Rect(x, y + header, inner, prestige.Height), bloodline)) saveBloodline();

            float buttonY = panel.yMax - pad - buttonHeight;
            int back = nav.NextId;
            if (nav.Horizontal(back) > 0) nav.SetFocus(back + 1);
            else if (nav.Horizontal(back + 1) < 0) nav.SetFocus(back);
            if (UiWidgets.Button(nav, new Rect(x, buttonY, buttonWidth, buttonHeight), "Back")) result = Result.Back;
            if (UiWidgets.Button(nav, new Rect(panel.xMax - pad - buttonWidth, buttonY, buttonWidth, buttonHeight), "Hatch", true, true))
                result = Result.Hatch;
            nav.EndPass();
            return result;
        }
    }
}
