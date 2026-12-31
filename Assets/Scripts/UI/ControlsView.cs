using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// The controls list, grouped by who uses them and shared by the main menu and the pause menu. Keyboard keys are drawn as key caps with the
    /// gamepad button beside them. The rows mirror FlightInput, NymphInput, CommonInput, ProximityVoice and
    /// the marsh menu's mute key; update both when a binding changes.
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

        private readonly struct Group
        {
            public readonly string Name;
            public readonly Binding[] Bindings;

            public Group(string name, params Binding[] bindings)
            {
                Name = name;
                Bindings = bindings;
            }
        }

        private static readonly Group[] Groups =
        {
            new Group("ALWAYS",
                new Binding("Move", new[] { "W", "A", "S", "D" }, "Left stick"),
                new Binding("Look", new[] { "Mouse" }, "Right stick"),
                new Binding("Talk (hold, online marsh)", new[] { "V" }, "View"),
                new Binding("Mute others (online marsh)", new[] { "M" }, ""),
                new Binding("New life (after one ends)", new[] { "R" }, "Start"),
                new Binding("Menu", new[] { "Esc" }, "Start")),
            new Group("NYMPH",
                new Binding("Strike", new[] { "Space", "Click" }, "A / Cross"),
                new Binding("Dash", new[] { "Shift" }, "B / Circle"),
                new Binding("Turn the camera", new[] { "Mouse", "Right drag" }, "Right stick"),
                new Binding("Molt", new[] { "E" }, "Y / Triangle")),
            new Group("DRAGONFLY",
                new Binding("Climb", new[] { "Space" }, "RB"),
                new Binding("Drop", new[] { "Ctrl", "C" }, "LB"),
                new Binding("Focus · release to intercept", new[] { "Right click" }, "B / Circle"),
                new Binding("Dash · hold to flee", new[] { "Shift" }, "A / Cross · RT"),
                new Binding("Bite", new[] { "Click", "F" }, "X / Square"),
                new Binding("Lay eggs (hold)", new[] { "E" }, "Y / Triangle"),
                new Binding("Break free of a grab", new[] { "Shift" }, "A / Cross · RT")),
            new Group("MANTIS",
                new Binding("Pounce", new[] { "Space" }, "A / Cross"),
                new Binding("Grab", new[] { "Right click", "Q" }, "LT"),
                new Binding("Stalk (hold)", new[] { "Ctrl", "C" }, "LB"),
                new Binding("Sprint (hold)", new[] { "Shift" }, "L3"),
                new Binding("Bite (from hiding)", new[] { "Click", "F" }, "X / Square"),
                new Binding("Lay egg case (hold)", new[] { "E" }, "Y / Triangle")),
            new Group("ARENA",
                new Binding("Flutter (moth)", new[] { "Right click" }, "B / Circle"),
                new Binding("Dust Burst (moth)", new[] { "Q" }, "LT"),
                new Binding("Glide (mantis, gliding wings)", new[] { "Space" }, "A / Cross"),
                new Binding("Scoreboard (hold)", new[] { "Tab" }, "")),
        };

        // Sized so every row fits between the title and Back in the menus' panel, which stops 80 short of the screen's height.
        private const float RowHeight = 27f;
        private const float CapHeight = 23f;
        private const float GroupGap = 10f;

        /// <summary>Summed from rounded parts, as <see cref="Draw"/> steps, so rounding never squeezes the last row.</summary>
        public static float PanelHeight
        {
            get
            {
                float height = UiTheme.S(40f) * 2f + UiTheme.S(58f) + UiTheme.S(12f) + UiTheme.S(28f) + UiTheme.S(46f);
                for (int i = 0; i < Groups.Length; i++)
                    height += Groups[i].Bindings.Length * UiTheme.S(RowHeight) + (i > 0 ? UiTheme.S(GroupGap) : 0f);
                return height;
            }
        }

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
            float capHeight = UiTheme.S(CapHeight);
            float groupWidth = width * 0.15f;
            float actionWidth = width * 0.33f;
            float padWidth = width * 0.2f;
            for (int g = 0; g < Groups.Length; g++)
            {
                if (g > 0) y += UiTheme.S(GroupGap);
                UiTheme.Label(new Rect(x, y, groupWidth, rowHeight), Groups[g].Name, RowGroup, UiTheme.Faint);
                Binding[] bindings = Groups[g].Bindings;
                for (int i = 0; i < bindings.Length; i++)
                {
                    Binding binding = bindings[i];
                    float actionX = x + groupWidth;
                    UiTheme.Label(new Rect(actionX, y, actionWidth, rowHeight), binding.Action, RowLeft, UiTheme.Text);
                    UiWidgets.KeyCaps(actionX + actionWidth, y + (rowHeight - capHeight) * 0.5f, binding.Keys, capHeight);
                    UiTheme.Label(new Rect(x + width - padWidth, y, padWidth, rowHeight), binding.Pad, RowRight, UiTheme.Muted);
                    y += rowHeight;
                }
            }

            float buttonHeight = UiTheme.S(46f);
            float footerY = panel.yMax - pad - buttonHeight;
            UiTheme.Divider(x, footerY - UiTheme.S(20f), width);
            return UiWidgets.Button(nav, new Rect(x + width - UiTheme.S(160f), footerY, UiTheme.S(160f), buttonHeight), "Back", primary: true);
        }

        private static GUIStyle rowGroup;
        private static GUIStyle rowLeft;
        private static GUIStyle rowRight;
        private static GUIStyle rowSource;

        private static GUIStyle RowGroup
        {
            get
            {
                Refresh();
                return rowGroup;
            }
        }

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
            rowGroup = new GUIStyle(UiTheme.Eyebrow) { alignment = TextAnchor.MiddleLeft };
            rowLeft = new GUIStyle(UiTheme.Muted16) { alignment = TextAnchor.MiddleLeft, wordWrap = false };
            rowRight = new GUIStyle(UiTheme.Muted16) { alignment = TextAnchor.MiddleRight, wordWrap = false };
        }
    }
}
