using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// The Mutation Snap after a molt in the live marsh: a compact strip low on the screen with a 10-second countdown bar,
    /// three emergence perk cards (1 / 2 / 3 or a click) and Skip (4 or a click). It never dims the screen, takes the
    /// mouse, or touches time, so the adult keeps flying while the player picks. Reads <see cref="GameSession.FastMolt"/>;
    /// GameSession owns the keys and the timer. Created once at start-up and kept across scenes.
    /// </summary>
    public sealed class FastMoltSnap : MonoBehaviour
    {
        private const float CardWidth = 240f;
        private const float CardHeight = 118f;
        private const float Gap = 10f;
        private const float SkipWidth = 84f;
        /// <summary>The last seconds the bar turns from accent to danger.</summary>
        private const float HurrySeconds = 3f;
        /// <summary>Raw pixels from the bottom, matching CombatHUD's unscaled vitality bar the strip must clear.</summary>
        private const float ClearOfVitality = 186f;

        private static readonly string[] Keys = { "1", "2", "3" };

        private FastMoltOffer shownOffer;
        private readonly string[] names = new string[FastMoltOffer.Choices];
        private readonly string[] descriptions = new string[FastMoltOffer.Choices];
        private int shownSeconds = -1;
        private string secondsText = "";
        private GUIStyle titleStyle;
        private GUIStyle timeStyle;
        private GUIStyle keyStyle;
        private GUIStyle nameStyle;
        private GUIStyle descStyle;
        private GUIStyle skipStyle;
        private float stylesScale = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("FastMoltSnap");
            DontDestroyOnLoad(go);
            go.AddComponent<FastMoltSnap>();
        }

        private static FastMoltOffer Current
        {
            get
            {
                if (!GameSession.Exists) return null;
                GameSession session = GameSession.Instance;
                // Full-screen menus (pause, recap) and fades sit over the strip; the timer keeps its own rules.
                if (session.IsTransitioning || session.Screens.Current != MenuScreen.None) return null;
                return session.FastMolt;
            }
        }

        private void Update()
        {
            FastMoltOffer offer = Current;
            if (offer == null)
            {
                shownOffer = null;
                return;
            }
            if (offer != shownOffer) Cache(offer);
            int seconds = offer.Timer.SecondsLeft;
            if (seconds == shownSeconds) return;
            // Rebuilt once a second, not every frame.
            shownSeconds = seconds;
            secondsText = seconds + "s";
        }

        private void Cache(FastMoltOffer offer)
        {
            shownOffer = offer;
            shownSeconds = -1;
            for (int i = 0; i < names.Length; i++)
            {
                MidRunPerks.Definition perk = i < offer.PerkIds.Count ? MidRunPerks.Get(offer.PerkIds[i]) : null;
                names[i] = perk != null ? perk.Name : null;
                descriptions[i] = perk != null ? perk.Description : null;
            }
        }

        private void OnGUI()
        {
            FastMoltOffer offer = Current;
            if (offer == null || offer != shownOffer) return;
            UiTheme.Begin();
            GUI.depth = -40; // above scene HUDs, below the run screens
            EnsureStyles();

            int count = Mathf.Min(offer.PerkIds.Count, FastMoltOffer.Choices);
            float card = UiTheme.S(CardWidth);
            float gap = UiTheme.S(Gap);
            float skip = UiTheme.S(SkipWidth);
            float pad = UiTheme.S(12f);
            float width = pad * 2f + card * count + gap * count + skip;
            float height = pad * 2f + UiTheme.S(28f) + UiTheme.S(CardHeight);
            // Low on the screen, above the vitality bar: clear of the crosshair, where a locked flight cursor would sit.
            var panel = new Rect((Screen.width - width) * 0.5f, Screen.height - height - ClearOfVitality, width, height);
            UiTheme.Fill(panel, new Color(UiTheme.Panel.r, UiTheme.Panel.g, UiTheme.Panel.b, 0.78f), UiTheme.S(12f), UiTheme.Line);

            float x = panel.x + pad;
            float y = panel.y + pad;
            float inner = width - pad * 2f;
            UiTheme.Label(new Rect(x, y, inner * 0.6f, UiTheme.S(20f)), "Mutation Snap", titleStyle, UiTheme.Accent);
            UiTheme.Label(new Rect(x + inner * 0.6f, y, inner * 0.4f, UiTheme.S(20f)), secondsText, timeStyle, UiTheme.Text);
            DrawTimerBar(new Rect(x, y + UiTheme.S(22f), inner, Mathf.Max(2f, UiTheme.S(4f))), offer.Timer);

            float top = y + UiTheme.S(28f);
            bool canClick = Cursor.lockState != CursorLockMode.Locked;
            for (int i = 0; i < count; i++)
            {
                if (names[i] == null) continue;
                var rect = new Rect(x + i * (card + gap), top, card, UiTheme.S(CardHeight));
                if (DrawCard(rect, i, canClick)) GameSession.Instance.PickFastMolt(i);
            }

            var skipRect = new Rect(x + count * (card + gap), top, skip, UiTheme.S(CardHeight));
            if (DrawSkip(skipRect, canClick)) GameSession.Instance.SkipFastMolt();
        }

        private void DrawTimerBar(Rect bar, FastMoltTimer timer)
        {
            UiTheme.Fill(bar, UiTheme.LineStrong);
            Color tone = timer.Remaining <= HurrySeconds ? UiTheme.Danger : UiTheme.Accent;
            UiTheme.Fill(new Rect(bar.x, bar.y, bar.width * timer.FractionLeft, bar.height), tone);
        }

        private bool DrawCard(Rect rect, int index, bool canClick)
        {
            bool hover = canClick && rect.Contains(Event.current.mousePosition);
            UiTheme.Fill(rect, hover ? UiTheme.Hover : UiTheme.Raised, UiTheme.S(8f), hover ? UiTheme.Accent : UiTheme.Line);
            float pad = UiTheme.S(8f);
            float key = UiTheme.S(20f);
            UiTheme.Fill(new Rect(rect.x + pad, rect.y + pad, key, key), UiTheme.Ink, UiTheme.S(4f), UiTheme.LineStrong);
            UiTheme.Label(new Rect(rect.x + pad, rect.y + pad, key, key), Keys[index], keyStyle, UiTheme.Text);
            UiTheme.Label(new Rect(rect.x + pad * 2f + key, rect.y + pad, rect.width - pad * 3f - key, key), names[index], nameStyle, UiTheme.Text);
            UiTheme.Label(new Rect(rect.x + pad, rect.y + pad * 2f + key, rect.width - pad * 2f, rect.height - pad * 3f - key),
                descriptions[index], descStyle, UiTheme.Muted);
            return canClick && GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private bool DrawSkip(Rect rect, bool canClick)
        {
            bool hover = canClick && rect.Contains(Event.current.mousePosition);
            UiTheme.Fill(rect, hover ? UiTheme.Hover : UiTheme.Raised, UiTheme.S(8f), UiTheme.Line);
            UiTheme.Label(rect, "Skip\n(4)", skipStyle, hover ? UiTheme.Text : UiTheme.Muted);
            return canClick && GUI.Button(rect, GUIContent.none, GUIStyle.none);
        }

        private void EnsureStyles()
        {
            if (titleStyle != null && Mathf.Approximately(stylesScale, UiTheme.Scale)) return;
            stylesScale = UiTheme.Scale;
            titleStyle = new GUIStyle(UiTheme.Subheading) { alignment = TextAnchor.MiddleLeft, wordWrap = false };
            timeStyle = new GUIStyle(UiTheme.Subheading) { alignment = TextAnchor.MiddleRight, wordWrap = false };
            keyStyle = new GUIStyle(UiTheme.Small) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
            nameStyle = new GUIStyle(UiTheme.Body) { alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
            descStyle = new GUIStyle(UiTheme.Small) { alignment = TextAnchor.UpperLeft, wordWrap = true, clipping = TextClipping.Clip };
            skipStyle = new GUIStyle(UiTheme.Body) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
        }
    }
}
