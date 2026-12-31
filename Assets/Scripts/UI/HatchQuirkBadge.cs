using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// Flashes this life's <see cref="HatchQuirk"/> for <see cref="ShowSeconds"/> when a new juvenile hatches in the live
    /// marsh: a small badge in the upper middle of the screen ("HATCH QUIRK · Hyper-Metabolic" over its one-line effect)
    /// that fades in and out and never takes input. It waits until menus and fades are gone, so a hatch under Species
    /// Select or the recap still shows its badge once play starts. Created once at start-up and kept across scenes.
    /// </summary>
    public sealed class HatchQuirkBadge : MonoBehaviour
    {
        public const float ShowSeconds = 2.5f;
        private const float FadeSeconds = 0.25f;
        /// <summary>Raw fraction of the screen height from the top: below the run clock, above the crosshair.</summary>
        private const float TopFraction = 0.17f;

        private int shownRoll;
        private float age = -1f;
        private string title = "";
        private string effect = "";
        private GUIStyle titleStyle;
        private GUIStyle effectStyle;
        private float stylesScale = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("HatchQuirkBadge");
            DontDestroyOnLoad(go);
            go.AddComponent<HatchQuirkBadge>();
        }

        private static bool PlayVisible(GameSession session) =>
            !session.IsTransitioning && session.Screens.Current == MenuScreen.None && !session.InArena;

        private void Update()
        {
            if (!GameSession.Exists)
            {
                age = -1f;
                return;
            }
            GameSession session = GameSession.Instance;
            HatchQuirk quirk = session.HatchQuirk;
            if (quirk == null)
            {
                age = -1f;
                return;
            }
            if (session.HatchQuirkRolls != shownRoll && PlayVisible(session))
            {
                shownRoll = session.HatchQuirkRolls;
                title = quirk.BadgeTitle;
                effect = quirk.Description;
                age = 0f;
            }
            if (age < 0f) return;
            age += Time.unscaledDeltaTime;
            if (age >= ShowSeconds) age = -1f;
        }

        private void OnGUI()
        {
            if (age < 0f || !GameSession.Exists || !PlayVisible(GameSession.Instance)) return;
            UiTheme.Begin();
            GUI.depth = -30;
            EnsureStyles();

            float alpha = Mathf.Clamp01(Mathf.Min(age, ShowSeconds - age) / FadeSeconds);
            float pad = UiTheme.S(14f);
            float width = Mathf.Max(UiTheme.Width(titleStyle, title), UiTheme.Width(effectStyle, effect)) + pad * 2f;
            float titleHeight = UiTheme.S(24f);
            float effectHeight = UiTheme.S(20f);
            float height = pad * 1.4f + titleHeight + effectHeight;
            // A slight drop-in as it appears.
            float drop = (1f - alpha) * UiTheme.S(10f);
            var panel = new Rect((Screen.width - width) * 0.5f, Screen.height * TopFraction - drop, width, height);
            Color fill = UiTheme.Panel;
            fill.a *= alpha;
            Color accent = UiTheme.Accent;
            accent.a = alpha;
            UiTheme.Fill(panel, fill, UiTheme.S(10f), accent);

            Color muted = UiTheme.Muted;
            muted.a = alpha;
            float y = panel.y + pad * 0.7f;
            UiTheme.Label(new Rect(panel.x, y, width, titleHeight), title, titleStyle, accent);
            UiTheme.Label(new Rect(panel.x, y + titleHeight, width, effectHeight), effect, effectStyle, muted);
        }

        private void EnsureStyles()
        {
            if (titleStyle != null && Mathf.Approximately(stylesScale, UiTheme.Scale)) return;
            stylesScale = UiTheme.Scale;
            titleStyle = new GUIStyle(UiTheme.Subheading) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
            effectStyle = new GUIStyle(UiTheme.Small) { alignment = TextAnchor.MiddleCenter, wordWrap = false, fontSize = UiTheme.TextSize(14f) };
        }
    }
}
