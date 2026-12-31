using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// The controls list, shared by the main menu and the pause menu. Keyboard keys are drawn as key caps with the
    /// gamepad button beside them. The rows mirror FlightInput, NymphInput, CommonInput and ProximityVoice; update
    /// both when a binding changes.
    /// </summary>
    public sealed class ControlsView
    {
        private readonly struct Binding
        {
            public readonly string Action;
            public readonly string[] Keys;
            public readonly string Pad;

            public Binding(string action, string[] keys, string pad)
            {
                Action = action;
                Keys = keys;
                Pad = pad;
            }
        }

        private static readonly Binding[] Bindings =
        {
            new Binding("Move", new[] { "W", "A", "S", "D" }, "Left stick"),
            new Binding("Look · orbit camera", new[] { "Mouse" }, "Right stick"),
            new Binding("Orbit camera (juvenile)", new[] { "Mouse", "Right drag" }, "Right stick"),
            new Binding("Bite", new[] { "Click", "F" }, "X / Square"),
            new Binding("Strike (nymph)", new[] { "Space", "Click" }, "A / Cross"),
            new Binding("Dash (tap) · Flee (hold)", new[] { "Shift" }, "A / Cross · RT"),
            new Binding("Focus (hold) / Intercept (release)", new[] { "Right click" }, "B / Circle"),
            new Binding("Flutter (moth)", new[] { "Right click" }, "B / Circle"),
            new Binding("Dust Burst (moth)", new[] { "Q" }, "LT"),
            new Binding("Pounce · hold to glide (mantis)", new[] { "Space" }, "A / Cross"),
            new Binding("Sprint (mantis)", new[] { "Shift" }, "L3"),
            new Binding("Stalk · keeps cover (mantis)", new[] { "Ctrl", "C" }, "LB"),
            new Binding("Grab (mantis)", new[] { "Right click", "Q" }, "LT"),
            new Binding("Molt · Lay eggs (hold)", new[] { "E" }, "Y / Triangle"),
            new Binding("Respawn · New life", new[] { "R" }, "Start"),
            new Binding("Push-to-talk", new[] { "V" }, "View"),
            new Binding("Mute other players", new[] { "M" }, ""),
            new Binding("Menu", new[] { "Esc" }, "Start"),
        };

        private const float RowHeight = 47f;

        public static float PanelHeight => UiTheme.S(60f + 40f + 58f + Bindings.Length * RowHeight + 40f + 46f + 40f);

        /// <summary>Draws the list inside <paramref name="panel"/>. Returns true when Back is pressed.</summary>
        public bool Draw(UiNav nav, Rect panel)
        {
            float pad = UiTheme.S(40f);
            float x = panel.x + pad;
            float width = panel.width - pad * 2f;
            float y = panel.y + pad;

            GUI.Label(new Rect(x, y, width, UiTheme.S(40f)), "Controls", UiTheme.Heading);
            y += UiTheme.S(58f);
            UiTheme.Divider(x, y, width);
            y += UiTheme.S(12f);

            float rowHeight = UiTheme.S(RowHeight);
            float capHeight = UiTheme.S(30f);
            float actionWidth = width * 0.46f;
            float padWidth = width * 0.24f;
            for (int i = 0; i < Bindings.Length; i++)
            {
                Binding binding = Bindings[i];
                var row = new Rect(x, y, width, rowHeight);
                UiTheme.Label(new Rect(row.x, row.y, actionWidth, rowHeight), binding.Action, RowLeft, UiTheme.Text);
                UiWidgets.KeyCaps(row.x + actionWidth, row.y + (rowHeight - capHeight) * 0.5f, binding.Keys, capHeight);
                UiTheme.Label(new Rect(row.xMax - padWidth, row.y, padWidth, rowHeight), binding.Pad, RowRight, UiTheme.Muted);
                y += rowHeight;
            }

            float buttonHeight = UiTheme.S(46f);
            float footerY = panel.yMax - pad - buttonHeight;
            UiTheme.Divider(x, footerY - UiTheme.S(20f), width);
            return UiWidgets.Button(nav, new Rect(x + width - UiTheme.S(160f), footerY, UiTheme.S(160f), buttonHeight), "Back", primary: true);
        }

        private static GUIStyle rowLeft;
        private static GUIStyle rowRight;
        private static GUIStyle rowSource;

        private static GUIStyle RowLeft
        {
            get
            {
                Refresh();
                return rowLeft;
            }
        }

        private static GUIStyle RowRight
        {
            get
            {
                Refresh();
                return rowRight;
            }
        }

        private static void Refresh()
        {
            if (rowSource == UiTheme.Body && rowLeft != null) return;
            rowSource = UiTheme.Body;
            rowLeft = new GUIStyle(UiTheme.Body) { alignment = TextAnchor.MiddleLeft, wordWrap = false };
            rowRight = new GUIStyle(UiTheme.Muted16) { alignment = TextAnchor.MiddleRight, wordWrap = false };
        }
    }
}
