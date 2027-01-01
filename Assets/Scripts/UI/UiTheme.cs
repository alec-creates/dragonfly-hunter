using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// The one look every IMGUI screen shares: flat dark teal panels, off-white text, a single amber accent kept for
    /// focus and key numbers, and Inter (SIL Open Font License, Assets/Resources/Fonts) in three weights.
    /// Sizes are authored for 1080p and scaled with the screen (<see cref="S"/>), so text stays sharp at 1440p and
    /// 16:10 instead of being stretched. Call <see cref="Begin"/> at the top of an OnGUI.
    /// Older screens laid out with GUILayout pick the theme up through <see cref="Skin"/>.
    /// </summary>
    public static class UiTheme
    {
        public static readonly Color Ink = new Color32(0x0A, 0x13, 0x12, 0xFF);
        public static readonly Color Panel = new Color32(0x0F, 0x1A, 0x19, 0xEB);
        public static readonly Color PanelSolid = new Color32(0x12, 0x1E, 0x1D, 0xFF);
        public static readonly Color Raised = new Color32(0x18, 0x26, 0x24, 0xF2);
        public static readonly Color Hover = new Color32(0x20, 0x31, 0x2E, 0xF5);
        public static readonly Color Line = new Color(1f, 1f, 1f, 0.09f);
        public static readonly Color LineStrong = new Color(1f, 1f, 1f, 0.22f);
        public static readonly Color Text = new Color32(0xEC, 0xEA, 0xE4, 0xFF);
        public static readonly Color Muted = new Color32(0xA2, 0xAD, 0xA8, 0xFF);
        public static readonly Color Faint = new Color32(0x8A, 0x96, 0x91, 0xFF);
        public static readonly Color Accent = new Color32(0xE8, 0xA3, 0x3D, 0xFF);
        public static readonly Color Danger = new Color32(0xE0, 0x6C, 0x5F, 0xFF);

        /// <summary>Reference resolution the sizes below are written for.</summary>
        public const float ReferenceHeight = 1080f;
        public const float ReferenceWidth = 1920f;

        private static Font regular;
        private static Font semiBold;
        private static Font bold;
        private static float builtScale = -1f;
        private static GUISkin skin;
        private static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();

        public static GUIStyle Title { get; private set; }
        public static GUIStyle Heading { get; private set; }
        public static GUIStyle Subheading { get; private set; }
        public static GUIStyle Body { get; private set; }
        public static GUIStyle BodyRight { get; private set; }
        public static GUIStyle Muted16 { get; private set; }
        public static GUIStyle Small { get; private set; }
        public static GUIStyle SmallRight { get; private set; }
        public static GUIStyle Eyebrow { get; private set; }
        public static GUIStyle MenuItem { get; private set; }
        public static GUIStyle ButtonText { get; private set; }
        public static GUIStyle Tab { get; private set; }
        public static GUIStyle KeyCap { get; private set; }
        public static GUIStyle BigNumber { get; private set; }
        public static GUIStyle SliderHit { get; private set; }
        public static GUIStyle ThumbHit { get; private set; }

        // The in-play readouts' text, from the skin's label.
        public static GUIStyle HudLabel { get; private set; }
        public static GUIStyle HudCaption { get; private set; }
        public static GUIStyle HudKeys { get; private set; }
        public static GUIStyle HudCentre { get; private set; }
        public static GUIStyle HudMessage { get; private set; }
        public static GUIStyle HudWarning { get; private set; }
        public static GUIStyle HudBig { get; private set; }
        public static GUIStyle HudSub { get; private set; }

        /// <summary>The smallest in-play text in screen pixels: under this Inter is hard to read at 720p.</summary>
        private const int MinHudTextSize = 11;
        private static readonly Color MarkOutline = new Color(0.02f, 0.05f, 0.05f, 0.8f);

        /// <summary>Screen pixels per reference pixel. 1 at 1080p, 1.33 at 1440p; never wider than the screen allows.</summary>
        public static float Scale => Mathf.Max(0.5f, Mathf.Min(Screen.height / ReferenceHeight, Screen.width / ReferenceWidth * 1.25f));

        /// <summary>A reference-pixel length in screen pixels.</summary>
        public static float S(float referencePixels) => Mathf.Round(referencePixels * Scale);

        /// <summary>A font size for in-play text: scaled like <see cref="S"/>, but never too small to read.</summary>
        public static int TextSize(float referencePixels) => Mathf.Max(MinHudTextSize, Mathf.RoundToInt(referencePixels * Scale));

        public static Font Regular => regular != null ? regular : regular = LoadFont("Fonts/Inter-Regular");
        public static Font SemiBold => semiBold != null ? semiBold : semiBold = LoadFont("Fonts/Inter-SemiBold");
        public static Font Bold => bold != null ? bold : bold = LoadFont("Fonts/Inter-Bold");

        /// <summary>The themed skin for GUILayout screens, at the current scale.</summary>
        public static GUISkin Skin
        {
            get
            {
                Ensure();
                return skin;
            }
        }

        /// <summary>Call first in OnGUI: builds or rescales the styles and switches GUI.skin to the theme.</summary>
        public static void Begin()
        {
            Ensure();
            GUI.skin = skin;
        }

        // ---------- Drawing helpers ----------

        /// <summary>A flat rounded rectangle, optionally with a 1 px outline. Radius is in screen pixels.</summary>
        public static void Fill(Rect rect, Color color, float radius = 0f, Color? outline = null)
        {
            if (Event.current.type != EventType.Repaint) return;
            Texture2D white = Texture2D.whiteTexture;
            if (color.a > 0f)
                GUI.DrawTexture(rect, white, ScaleMode.StretchToFill, true, 0f, Multiply(GUI.color, color), Vector4.zero, radius);
            if (outline.HasValue)
            {
                float w = Mathf.Max(1f, Mathf.Floor(builtScale));
                GUI.DrawTexture(rect, white, ScaleMode.StretchToFill, true, 0f, Multiply(GUI.color, outline.Value), new Vector4(w, w, w, w), radius);
            }
        }

        /// <summary>A hairline divider.</summary>
        public static void Divider(float x, float y, float width) => Fill(new Rect(x, y, width, Mathf.Max(1f, S(1f))), Line);

        /// <summary>Darkens the whole screen.</summary>
        public static void Dim(float alpha) => Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(0.02f, 0.05f, 0.05f, alpha));

        /// <summary>
        /// The colour to hand a style so its text shows as <paramref name="color"/>. In linear colour space IMGUI darkens
        /// text colours but not textures, which turned the accent brown and the warning red nearly black.
        /// </summary>
        private static Color Drawn(Color color) => QualitySettings.activeColorSpace == ColorSpace.Linear ? color.gamma : color;

        /// <summary>Text in a style with a colour, without changing the style.</summary>
        public static void Label(Rect rect, string text, GUIStyle style, Color color)
        {
            Color old = style.normal.textColor;
            style.normal.textColor = Drawn(color);
            GUI.Label(rect, text, style);
            style.normal.textColor = old;
        }

        /// <summary>A label with a thin dark edge, for marks drawn straight over the world: bright water would swallow them.</summary>
        public static void OutlinedLabel(Rect rect, string text, GUIStyle style, Color color)
        {
            float edge = Mathf.Max(1f, S(1f));
            Color dark = MarkOutline;
            dark.a *= color.a;
            Label(new Rect(rect.x - edge, rect.y, rect.width, rect.height), text, style, dark);
            Label(new Rect(rect.x + edge, rect.y, rect.width, rect.height), text, style, dark);
            Label(new Rect(rect.x, rect.y - edge, rect.width, rect.height), text, style, dark);
            Label(new Rect(rect.x, rect.y + edge, rect.width, rect.height), text, style, dark);
            Label(rect, text, style, color);
        }

        public static float Height(GUIStyle style, string text, float width) => style.CalcHeight(new GUIContent(text), width);

        public static float Width(GUIStyle style, string text) => style.CalcSize(new GUIContent(text)).x;

        private static Color Multiply(Color a, Color b) => new Color(a.r * b.r, a.g * b.g, a.b * b.b, a.a * b.a);

        // ---------- Build ----------

        private static void Ensure()
        {
            float scale = Scale;
            if (skin != null && Mathf.Abs(scale - builtScale) < 0.001f) return;
            builtScale = scale;
            BuildStyles();
            BuildSkin();
            BuildHudStyles();
        }

        private static GUIStyle MakeText(Font font, float size, Color color, TextAnchor anchor = TextAnchor.UpperLeft, bool wrap = false)
        {
            var style = new GUIStyle
            {
                font = font,
                fontSize = Mathf.Max(8, Mathf.RoundToInt(size * builtScale)),
                alignment = anchor,
                wordWrap = wrap,
                richText = false,
                clipping = TextClipping.Overflow,
            };
            style.normal.textColor = Drawn(color);
            return style;
        }

        private static void BuildStyles()
        {
            Title = MakeText(Bold, 60f, Text);
            Heading = MakeText(SemiBold, 30f, Text);
            Subheading = MakeText(SemiBold, 20f, Text);
            Body = MakeText(Regular, 18f, Text, TextAnchor.UpperLeft, true);
            BodyRight = MakeText(Regular, 18f, Text, TextAnchor.UpperRight);
            Muted16 = MakeText(Regular, 16f, Muted, TextAnchor.UpperLeft, true);
            Small = MakeText(Regular, 14f, Faint);
            SmallRight = MakeText(Regular, 14f, Faint, TextAnchor.LowerRight);
            Eyebrow = MakeText(SemiBold, 14f, Accent);
            MenuItem = MakeText(Regular, 22f, Text, TextAnchor.MiddleLeft);
            ButtonText = MakeText(SemiBold, 17f, Text, TextAnchor.MiddleCenter);
            Tab = MakeText(SemiBold, 17f, Muted, TextAnchor.MiddleCenter);
            KeyCap = MakeText(SemiBold, 15f, Text, TextAnchor.MiddleCenter);
            BigNumber = MakeText(Bold, 56f, Accent, TextAnchor.MiddleLeft);

            // Invisible hit areas for sliders; the visible track and thumb are drawn by UiWidgets.
            SliderHit = new GUIStyle { fixedHeight = S(22f) };
            ThumbHit = new GUIStyle { fixedWidth = S(18f), fixedHeight = S(22f) };
        }

        private static void BuildHudStyles()
        {
            HudLabel = MakeHud(20f, TextAnchor.UpperLeft);
            HudCaption = MakeHud(15f, TextAnchor.UpperLeft);
            HudKeys = MakeHud(18f, TextAnchor.MiddleCenter);
            HudCentre = MakeHud(24f, TextAnchor.MiddleCenter);
            HudMessage = MakeHud(24f, TextAnchor.MiddleCenter, FontStyle.Bold);
            HudWarning = MakeHud(30f, TextAnchor.MiddleCenter, FontStyle.Bold);
            HudBig = MakeHud(36f, TextAnchor.MiddleCenter, FontStyle.Bold);
            HudSub = MakeHud(22f, TextAnchor.MiddleCenter);
        }

        private static GUIStyle MakeHud(float size, TextAnchor anchor, FontStyle weight = FontStyle.Normal) =>
            new GUIStyle(skin.label) { fontSize = TextSize(size), alignment = anchor, fontStyle = weight, wordWrap = false };

        private static void BuildSkin()
        {
            if (skin == null)
            {
                skin = ScriptableObject.CreateInstance<GUISkin>();
                skin.hideFlags = HideFlags.HideAndDontSave;
            }
            skin.font = Regular;

            skin.label = MakeText(Regular, 15f, Text, TextAnchor.UpperLeft, true);
            skin.label.padding = Offset(2, 2, 2, 2);

            int r = 6;
            skin.box = new GUIStyle(skin.label)
            {
                padding = Offset(14, 14, 12, 12),
                border = Offset(r, r, r, r),
                alignment = TextAnchor.UpperLeft,
            };
            skin.box.normal.background = Solid("box", Panel, r);

            skin.button = MakeText(SemiBold, 15f, Text, TextAnchor.MiddleCenter);
            skin.button.padding = Offset(12, 12, 7, 7);
            skin.button.margin = Offset(2, 2, 3, 3);
            skin.button.border = Offset(r, r, r, r);
            skin.button.normal.background = Solid("button", Raised, r, LineStrong);
            skin.button.hover.background = Solid("buttonHover", Hover, r, LineStrong);
            skin.button.hover.textColor = Drawn(Text);
            skin.button.active.background = Solid("buttonActive", Hover, r, Accent);
            skin.button.active.textColor = Drawn(Text);
            skin.button.wordWrap = true;

            skin.toggle = MakeText(Regular, 15f, Text, TextAnchor.MiddleLeft);
            skin.toggle.padding = Offset(26, 2, 3, 3);
            skin.toggle.margin = Offset(2, 2, 3, 3);
            skin.toggle.border = Offset(4, 4, 4, 4);
            skin.toggle.overflow = Offset(0, 0, 0, 0);
            skin.toggle.imagePosition = ImagePosition.TextOnly;
            skin.toggle.normal.background = CheckBox(false);
            skin.toggle.onNormal.background = CheckBox(true);
            skin.toggle.hover.background = CheckBox(false);
            skin.toggle.onHover.background = CheckBox(true);
            skin.toggle.hover.textColor = Drawn(Text);
            skin.toggle.onNormal.textColor = Drawn(Text);
            skin.toggle.onHover.textColor = Drawn(Text);
            skin.toggle.contentOffset = Vector2.zero;

            skin.textField = MakeText(Regular, 15f, Text, TextAnchor.MiddleLeft);
            skin.textField.padding = Offset(8, 8, 6, 6);
            skin.textField.margin = Offset(2, 2, 3, 3);
            skin.textField.border = Offset(4, 4, 4, 4);
            skin.textField.normal.background = Solid("field", Ink, 4, LineStrong);
            skin.textField.focused.background = Solid("fieldFocus", Ink, 4, Accent);
            skin.textField.focused.textColor = Drawn(Text);
            skin.textField.hover.textColor = Drawn(Text);
            skin.textArea = new GUIStyle(skin.textField) { wordWrap = true };

            skin.scrollView = new GUIStyle();
            skin.verticalScrollbar = new GUIStyle { fixedWidth = S(6f), margin = Offset(4, 0, 0, 0), border = Offset(2, 2, 2, 2) };
            skin.verticalScrollbar.normal.background = Solid("scrollTrack", Line, 2);
            skin.verticalScrollbarThumb = new GUIStyle { fixedWidth = S(6f), border = Offset(2, 2, 2, 2) };
            skin.verticalScrollbarThumb.normal.background = Solid("scrollThumb", LineStrong, 2);
            skin.verticalScrollbarUpButton = new GUIStyle();
            skin.verticalScrollbarDownButton = new GUIStyle();
            skin.horizontalScrollbar = new GUIStyle { fixedHeight = 0f };
            skin.horizontalScrollbarThumb = new GUIStyle();
            skin.horizontalScrollbarLeftButton = new GUIStyle();
            skin.horizontalScrollbarRightButton = new GUIStyle();

            skin.horizontalSlider = new GUIStyle { fixedHeight = S(18f), border = Offset(2, 2, 2, 2), margin = Offset(4, 4, 8, 8) };
            skin.horizontalSlider.normal.background = Solid("sliderTrack", LineStrong, 2);
            skin.horizontalSliderThumb = new GUIStyle { fixedWidth = S(14f), fixedHeight = S(18f), border = Offset(3, 3, 3, 3) };
            skin.horizontalSliderThumb.normal.background = Solid("sliderThumb", Text, 3);
            skin.horizontalSliderThumb.hover.background = Solid("sliderThumbHover", Accent, 3);
            skin.horizontalSliderThumb.active.background = Solid("sliderThumbHover", Accent, 3);

            skin.window = new GUIStyle(skin.box);
            skin.settings.cursorColor = Accent;
            skin.settings.selectionColor = new Color(Accent.r, Accent.g, Accent.b, 0.35f);
        }

        private static RectOffset Offset(int left, int right, int top, int bottom) =>
            new RectOffset(Mathf.RoundToInt(left * builtScale), Mathf.RoundToInt(right * builtScale),
                Mathf.RoundToInt(top * builtScale), Mathf.RoundToInt(bottom * builtScale));

        private static Font LoadFont(string path)
        {
            Font font = Resources.Load<Font>(path);
            if (font == null)
            {
                Debug.LogWarning("UI font missing at Resources/" + path + "; using the built-in font.");
                font = GUI.skin != null ? GUI.skin.font : null;
            }
            return font;
        }

        // ---------- Textures ----------

        /// <summary>A background for a GUIStyle: fill colour, optional outline, rounded corners.</summary>
        private static Texture2D Solid(string key, Color fill, int radius, Color? outline = null)
        {
            key = "s:" + key;
            if (textures.TryGetValue(key, out Texture2D cached) && cached != null) return cached;
            Texture2D tex = outline.HasValue ? Paint(fill, outline.Value, radius, true) : Paint(fill, fill, radius, false);
            textures[key] = tex;
            return tex;
        }

        private static Texture2D CheckBox(bool on)
        {
            string key = on ? "s:checkOn" : "s:checkOff";
            if (textures.TryGetValue(key, out Texture2D cached) && cached != null) return cached;
            Texture2D tex = on ? Paint(Accent, Accent, 4, false) : Paint(Ink, LineStrong, 4, true);
            textures[key] = tex;
            return tex;
        }

        /// <summary>
        /// Paints a 32 px nine-slice tile with anti-aliased rounded corners. With <paramref name="withOutline"/> the 1 px edge
        /// uses <paramref name="edge"/> and the inside <paramref name="fill"/>.
        /// </summary>
        private static Texture2D Paint(Color fill, Color edge, int radius, bool withOutline)
        {
            const int size = 32;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
            };
            var pixels = new Color[size * size];
            float r = Mathf.Max(radius, 0.01f);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    // Distance outside the rounded rectangle (negative inside), measured from pixel centres.
                    float px = x + 0.5f, py = y + 0.5f;
                    float cx = Mathf.Clamp(px, r, size - r);
                    float cy = Mathf.Clamp(py, r, size - r);
                    float d = radius > 0 ? Vector2.Distance(new Vector2(px, py), new Vector2(cx, cy)) - r : -Mathf.Min(Mathf.Min(px, size - px), Mathf.Min(py, size - py));
                    float coverage = Mathf.Clamp01(0.5f - d);
                    bool onEdge = d > -1.5f;
                    Color c = withOutline && onEdge ? edge : fill;
                    c.a *= coverage;
                    pixels[y * size + x] = c;
                }
            }
            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }
    }
}
