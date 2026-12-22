using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// The themed controls every menu uses, drawn with plain GUI rects (no GUILayout) so keyboard focus from
    /// <see cref="UiNav"/> and the mouse act on the same control. Hover and focus get a quiet highlight; the amber
    /// accent marks only the focused item.
    /// </summary>
    public static class UiWidgets
    {
        /// <summary>A left-aligned entry in a menu stack. Returns true when clicked or submitted.</summary>
        public static bool MenuItem(UiNav nav, Rect rect, string text, bool enabled = true)
        {
            int id = nav.Item(rect);
            bool focused = nav.IsFocused(id) && enabled;
            if (focused)
            {
                UiTheme.Fill(rect, UiTheme.Hover, UiTheme.S(6f));
                UiTheme.Fill(new Rect(rect.x, rect.y + rect.height * 0.25f, UiTheme.S(3f), rect.height * 0.5f), UiTheme.Accent, UiTheme.S(1.5f));
            }
            var textRect = new Rect(rect.x + UiTheme.S(22f), rect.y, rect.width - UiTheme.S(30f), rect.height);
            UiTheme.Label(textRect, text, UiTheme.MenuItem, enabled ? UiTheme.Text : UiTheme.Faint);
            return Pressed(nav, id, rect, enabled);
        }

        /// <summary>A compact outlined button. <paramref name="primary"/> fills it a little brighter.</summary>
        public static bool Button(UiNav nav, Rect rect, string text, bool enabled = true, bool primary = false)
        {
            int id = nav.Item(rect);
            bool focused = nav.IsFocused(id) && enabled;
            Color fill = focused ? UiTheme.Hover : primary ? UiTheme.Raised : new Color(0f, 0f, 0f, 0f);
            Color edge = focused ? UiTheme.Accent : UiTheme.LineStrong;
            if (!enabled) edge = UiTheme.Line;
            UiTheme.Fill(rect, fill, UiTheme.S(6f), edge);
            UiTheme.Label(rect, text, UiTheme.ButtonText, enabled ? UiTheme.Text : UiTheme.Faint);
            return Pressed(nav, id, rect, enabled);
        }

        /// <summary>
        /// A labelled slider row: name on the left, track in the middle, value on the right. Left/right step it while focused.
        /// </summary>
        public static float Slider(UiNav nav, Rect row, string label, float value, float min, float max, float step, string valueText)
        {
            int id = nav.Item(row);
            bool focused = nav.IsFocused(id);
            if (focused) UiTheme.Fill(row, UiTheme.Hover, UiTheme.S(6f));

            float pad = UiTheme.S(16f);
            float labelWidth = row.width * 0.36f;
            float valueWidth = UiTheme.S(84f);
            UiTheme.Label(new Rect(row.x + pad, row.y, labelWidth, row.height), label, Middle(UiTheme.Body), UiTheme.Text);
            UiTheme.Label(new Rect(row.xMax - pad - valueWidth, row.y, valueWidth, row.height), valueText, MiddleRight(UiTheme.Body), focused ? UiTheme.Accent : UiTheme.Muted);

            float trackX = row.x + pad + labelWidth;
            float trackWidth = row.xMax - pad - valueWidth - UiTheme.S(20f) - trackX;
            float trackY = row.y + row.height * 0.5f;
            float t = Mathf.InverseLerp(min, max, value);
            float thick = Mathf.Max(2f, UiTheme.S(3f));
            UiTheme.Fill(new Rect(trackX, trackY - thick * 0.5f, trackWidth, thick), UiTheme.LineStrong, thick * 0.5f);
            UiTheme.Fill(new Rect(trackX, trackY - thick * 0.5f, trackWidth * t, thick), focused ? UiTheme.Accent : UiTheme.Text, thick * 0.5f);
            float knob = UiTheme.S(14f);
            UiTheme.Fill(new Rect(trackX + trackWidth * t - knob * 0.5f, trackY - knob * 0.5f, knob, knob), focused ? UiTheme.Accent : UiTheme.Text, knob * 0.5f);

            var hit = new Rect(trackX - knob * 0.5f, trackY - UiTheme.S(11f), trackWidth + knob, UiTheme.S(22f));
            float dragged = GUI.HorizontalSlider(hit, value, min, max, UiTheme.SliderHit, UiTheme.ThumbHit);
            if (!Mathf.Approximately(dragged, value))
            {
                nav.SetFocus(id);
                value = Snap(dragged, min, step);
            }
            int side = nav.Horizontal(id);
            if (side != 0) value = Snap(value + side * step, min, step);
            return Mathf.Clamp(value, min, max);
        }

        /// <summary>
        /// A labelled row of mutually exclusive choices. Left/right switch it while focused. Options marked in
        /// <paramref name="locked"/> are greyed, cannot be clicked, and are stepped over.
        /// </summary>
        public static int Choice(UiNav nav, Rect row, string label, string[] options, int selected,
                                 bool[] locked = null, float labelShare = 0.36f)
        {
            int id = nav.Item(row);
            bool focused = nav.IsFocused(id);
            if (focused) UiTheme.Fill(row, UiTheme.Hover, UiTheme.S(6f));

            float pad = UiTheme.S(16f);
            float labelWidth = row.width * labelShare;
            UiTheme.Label(new Rect(row.x + pad, row.y, labelWidth, row.height), label, Middle(UiTheme.Body), UiTheme.Text);

            float x = row.x + pad + labelWidth;
            float width = (row.xMax - pad - x) / options.Length;
            float height = UiTheme.S(36f);
            float y = row.y + (row.height - height) * 0.5f;
            UiTheme.Fill(new Rect(x, y, width * options.Length, height), new Color(0f, 0f, 0f, 0f), UiTheme.S(6f), UiTheme.LineStrong);
            for (int i = 0; i < options.Length; i++)
            {
                var cell = new Rect(x + i * width, y, width, height);
                bool on = i == selected;
                bool open = locked == null || !locked[i];
                if (on) UiTheme.Fill(cell, focused ? UiTheme.Accent : UiTheme.Text, UiTheme.S(6f));
                UiTheme.Label(cell, options[i], UiTheme.ButtonText, on ? UiTheme.Ink : open ? UiTheme.Muted : UiTheme.Faint);
                if (GUI.Button(cell, GUIContent.none, GUIStyle.none) && i != selected && open)
                {
                    nav.SetFocus(id);
                    selected = i;
                    UiSound.Click();
                }
            }
            int side = nav.Horizontal(id);
            if (side != 0)
            {
                int next = selected + side;
                while (next >= 0 && next < options.Length && locked != null && locked[next]) next += side;
                if (next < 0 || next >= options.Length) next = selected;
                if (next != selected) UiSound.Click();
                selected = next;
            }
            return selected;
        }

        /// <summary>A row of tabs with an amber underline under the open one. Left/right switch while focused.</summary>
        public static int Tabs(UiNav nav, Rect row, string[] names, int selected)
        {
            int id = nav.Item(row);
            bool focused = nav.IsFocused(id);
            float x = row.x;
            float gap = UiTheme.S(8f);
            for (int i = 0; i < names.Length; i++)
            {
                float width = UiTheme.Width(UiTheme.Tab, names[i]) + UiTheme.S(32f);
                var cell = new Rect(x, row.y, width, row.height);
                bool on = i == selected;
                if (focused && on) UiTheme.Fill(cell, UiTheme.Hover, UiTheme.S(6f));
                UiTheme.Label(cell, names[i], UiTheme.Tab, on ? UiTheme.Text : UiTheme.Muted);
                if (on) UiTheme.Fill(new Rect(cell.x + UiTheme.S(16f), cell.yMax - UiTheme.S(2f), cell.width - UiTheme.S(32f), UiTheme.S(2f)), UiTheme.Accent);
                if (GUI.Button(cell, GUIContent.none, GUIStyle.none) && !on)
                {
                    nav.SetFocus(id);
                    selected = i;
                    UiSound.Click();
                }
                x += width + gap;
            }
            int side = nav.Horizontal(id);
            if (side != 0)
            {
                int next = Mathf.Clamp(selected + side, 0, names.Length - 1);
                if (next != selected) UiSound.Click();
                selected = next;
            }
            return selected;
        }

        /// <summary>Draws key caps left to right from (x, y) and returns the width used.</summary>
        public static float KeyCaps(float x, float y, string[] keys, float height)
        {
            float start = x;
            float gap = UiTheme.S(6f);
            for (int i = 0; i < keys.Length; i++)
            {
                string key = keys[i];
                float width = Mathf.Max(height, UiTheme.Width(UiTheme.KeyCap, key) + UiTheme.S(20f));
                var cap = new Rect(x, y, width, height);
                UiTheme.Fill(cap, UiTheme.Raised, UiTheme.S(5f), UiTheme.LineStrong);
                // A slightly thicker bottom edge reads as a key.
                UiTheme.Fill(new Rect(cap.x + UiTheme.S(3f), cap.yMax - UiTheme.S(2f), cap.width - UiTheme.S(6f), UiTheme.S(1f)), UiTheme.LineStrong);
                UiTheme.Label(cap, key, UiTheme.KeyCap, UiTheme.Text);
                x += width + gap;
            }
            return x - start - (keys.Length > 0 ? gap : 0f);
        }

        /// <summary>The menu panel: flat, dark, rounded, with a faint outline.</summary>
        public static void Panel(Rect rect) => UiTheme.Fill(rect, UiTheme.Panel, UiTheme.S(12f), UiTheme.Line);

        /// <summary>Alpha for a short fade-in that started at <paramref name="since"/> (unscaled time).</summary>
        public static float FadeIn(float since, float duration = 0.18f) =>
            Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((Time.unscaledTime - since) / duration));

        private static bool Pressed(UiNav nav, int id, Rect rect, bool enabled)
        {
            if (!enabled) return false;
            bool pressed = GUI.Button(rect, GUIContent.none, GUIStyle.none) || nav.Submitted(id);
            if (pressed)
            {
                nav.SetFocus(id);
                UiSound.Click();
            }
            return pressed;
        }

        private static float Snap(float value, float min, float step) =>
            step > 0f ? min + Mathf.Round((value - min) / step) * step : value;

        private static GUIStyle middle;
        private static GUIStyle middleRight;
        private static GUIStyle middleSource;

        private static GUIStyle Middle(GUIStyle source)
        {
            Refresh(source);
            return middle;
        }

        private static GUIStyle MiddleRight(GUIStyle source)
        {
            Refresh(source);
            return middleRight;
        }

        // Body styles are rebuilt when the screen scale changes, so the row variants follow them.
        private static void Refresh(GUIStyle source)
        {
            if (middleSource == source && middle != null) return;
            middleSource = source;
            middle = new GUIStyle(source) { alignment = TextAnchor.MiddleLeft, wordWrap = false };
            middleRight = new GUIStyle(source) { alignment = TextAnchor.MiddleRight, wordWrap = false };
        }
    }
}
