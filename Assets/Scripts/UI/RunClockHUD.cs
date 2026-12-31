using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// The marsh run's clock, small at the top of the screen: the phase ("Dawn", "Midday", "Dusk — Nightfall Soon",
    /// "NIGHT — LETHAL"), the countdown to Dusk or Night, and a thin bar of the whole run with Dusk and Night marked. When
    /// Dusk or Night begins a short banner fades in and out below it. Reads the scene's <see cref="MarshDayCycle"/>, so
    /// online it shows the host's shared clock. Draws nothing outside a one-way run (timed runs off, the Arena, menus) or
    /// while gameplay is paused. Created once at start-up and kept across scenes.
    /// </summary>
    public sealed class RunClockHUD : MonoBehaviour
    {
        private const float BannerSeconds = 4.5f;
        private const float BannerFade = 0.5f;
        private const float FindEverySeconds = 1f;

        private static readonly string[] Titles = { "Dawn", "Midday", "Dusk — Nightfall Soon", "NIGHT — LETHAL" };

        private MarshDayCycle cycle;
        private float nextFind;
        private RunPhase lastPhase;
        private bool seenPhase;
        private RunPhase bannerPhase;
        private float bannerStart = -100f;
        private int shownSeconds = -1;
        private string countdown = "";
        private GUIStyle titleStyle;
        private GUIStyle lineStyle;
        private GUIStyle bannerTitleStyle;
        private GUIStyle bannerLineStyle;
        private float stylesScale = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("RunClockHUD");
            DontDestroyOnLoad(go);
            go.AddComponent<RunClockHUD>();
        }

        private bool Showing => cycle != null && cycle.isActiveAndEnabled && cycle.IsRunClock && !GameSession.GameplayPaused;

        private void Update()
        {
            if (cycle == null)
            {
                seenPhase = false;
                if (Time.unscaledTime < nextFind) return;
                nextFind = Time.unscaledTime + FindEverySeconds;
                cycle = FindAnyObjectByType<MarshDayCycle>();
                if (cycle == null) return;
            }
            if (!cycle.IsRunClock)
            {
                seenPhase = false;
                return;
            }

            RunPhase phase = cycle.Phase;
            // The first phase seen (joining mid-run, or a fresh marsh) gets no banner: only a change of phase does.
            if (seenPhase && phase != lastPhase && (phase == RunPhase.Dusk || phase == RunPhase.Night))
            {
                bannerPhase = phase;
                bannerStart = Time.unscaledTime;
            }
            lastPhase = phase;
            seenPhase = true;

            float left = phase == RunPhase.Dusk ? cycle.SecondsUntilNight : cycle.SecondsUntilDusk;
            int seconds = phase == RunPhase.Night ? -2 : Mathf.CeilToInt(left);
            if (seconds == shownSeconds) return;
            // Rebuilt once a second, not every frame.
            shownSeconds = seconds;
            if (phase == RunPhase.Night) countdown = "Birds hunt without rest";
            else countdown = (phase == RunPhase.Dusk ? "Night in " : "Dusk in ") + Clock(seconds);
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !Showing) return;
            UiTheme.Begin();
            EnsureStyles();

            RunPhase phase = cycle.Phase;
            Color tone = Tone(phase);
            // Compact, so it sits above the dive warning the flight HUD draws lower down the top of the screen.
            float width = UiTheme.S(280f);
            float x = (Screen.width - width) * 0.5f;
            float y = UiTheme.S(8f);
            Rect panel = new Rect(x, y, width, UiTheme.S(54f));
            UiTheme.Fill(panel, new Color(UiTheme.Panel.r, UiTheme.Panel.g, UiTheme.Panel.b, 0.62f), UiTheme.S(10f), UiTheme.Line);
            UiTheme.Label(new Rect(x, y + UiTheme.S(4f), width, UiTheme.S(20f)), Titles[(int)phase], titleStyle, tone);
            UiTheme.Label(new Rect(x, y + UiTheme.S(24f), width, UiTheme.S(16f)), countdown, lineStyle, UiTheme.Muted);
            DrawRunBar(new Rect(x + UiTheme.S(16f), y + UiTheme.S(44f), width - UiTheme.S(32f), Mathf.Max(2f, UiTheme.S(3f))), tone);

            DrawBanner();
        }

        private void DrawRunBar(Rect bar, Color tone)
        {
            MarshRunClock clock = cycle.RunClock;
            UiTheme.Fill(bar, UiTheme.LineStrong);
            UiTheme.Fill(new Rect(bar.x, bar.y, bar.width * cycle.RunProgress, bar.height), tone);
            Tick(bar, clock.DuskStart / clock.RunSeconds, UiTheme.Accent);
            Tick(bar, clock.NightStart / clock.RunSeconds, UiTheme.Danger);
        }

        private static void Tick(Rect bar, float share, Color color)
        {
            float w = Mathf.Max(1f, UiTheme.S(2f));
            UiTheme.Fill(new Rect(bar.x + bar.width * share - w * 0.5f, bar.y - w, w, bar.height + w * 2f), color);
        }

        private void DrawBanner()
        {
            float since = Time.unscaledTime - bannerStart;
            if (since < 0f || since > BannerSeconds) return;
            float alpha = Mathf.Clamp01(since / BannerFade) * Mathf.Clamp01((BannerSeconds - since) / BannerFade);
            bool night = bannerPhase == RunPhase.Night;
            Color tone = Tone(bannerPhase);
            tone.a = alpha;
            Color line = UiTheme.Text;
            line.a = alpha * 0.9f;

            float y = Screen.height * 0.2f;
            UiTheme.Label(new Rect(0f, y, Screen.width, UiTheme.S(40f)), night ? "NIGHT FALLS" : "DUSK", bannerTitleStyle, tone);
            UiTheme.Label(new Rect(0f, y + UiTheme.S(42f), Screen.width, UiTheme.S(24f)),
                night ? "The birds will not stop. Find cover." : "The birds grow bold. Find cover before nightfall.", bannerLineStyle, line);
        }

        private static Color Tone(RunPhase phase)
        {
            switch (phase)
            {
                case RunPhase.Dusk: return UiTheme.Accent;
                case RunPhase.Night: return UiTheme.Danger;
                default: return UiTheme.Text;
            }
        }

        private void EnsureStyles()
        {
            if (titleStyle != null && Mathf.Approximately(stylesScale, UiTheme.Scale)) return;
            stylesScale = UiTheme.Scale;
            titleStyle = Centered(UiTheme.Subheading);
            lineStyle = Centered(UiTheme.Small);
            lineStyle.fontSize = UiTheme.TextSize(14f);
            bannerTitleStyle = Centered(UiTheme.Heading);
            bannerLineStyle = Centered(UiTheme.Body);
        }

        private static GUIStyle Centered(GUIStyle from) => new GUIStyle(from) { alignment = TextAnchor.MiddleCenter, wordWrap = false };

        private static string Clock(int seconds)
        {
            if (seconds < 0) seconds = 0;
            int minutes = seconds / 60;
            int rest = seconds % 60;
            return minutes + ":" + (rest < 10 ? "0" : "") + rest;
        }
    }
}
