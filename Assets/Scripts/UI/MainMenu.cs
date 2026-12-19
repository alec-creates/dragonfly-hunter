using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// The first scene: a softly blurred, darkened view of the marsh with a left-aligned menu. Play runs Quick Play and
    /// Browse Marshes opens the marsh browser; both load the marsh and hand the request to its online panel
    /// (<see cref="MarshLaunch"/>), which runs it once sign-in finishes. Either way the run opens on Species Select and
    /// its loadout page (<see cref="GameSession.PlayFromMenu"/>), with the last pick focused. Customize opens the sandbox Creature Editor
    /// scene. Settings and Controls open in place.
    /// Which page is up is <see cref="ScreenFlow"/>'s call (owned by <see cref="GameSession"/>), not this component's.
    /// The build label sits in the bottom-right corner.
    /// </summary>
    public sealed class MainMenu : MonoBehaviour
    {
        [Tooltip("Blurred still of the marsh, made by the main menu builder.")]
        [SerializeField] private Texture2D backdrop;
        [SerializeField] private string marshScene = GameSession.AdultScene;
        [Tooltip("Seconds for one slow drift of the backdrop.")]
        [SerializeField] private float driftSeconds = 60f;

        private const float LeaveFadeSeconds = 0.3f;

        private readonly UiNav nav = new UiNav();
        private readonly SettingsView settingsView = new SettingsView();
        private readonly ControlsView controlsView = new ControlsView();
        private MenuScreen shown;
        private float pageOpenedAt;
        private float leavingAt = -1f;
        private MarshLaunch.Request leavingWith;
        private bool leavingToArena;
        private bool leavingToEditor;
        private bool quitting;
        private string buildLabel = "";
        private Texture2D shade;

        public bool IsLeaving => leavingAt >= 0f;
        public SettingsView Settings => settingsView;

        private static ScreenFlow Flow => GameSession.Instance.Screens;

        private void OnEnable() => GameSession.Instance.Screens.Changed += OnScreenChanged;

        private void OnDisable()
        {
            if (GameSession.Exists) GameSession.Instance.Screens.Changed -= OnScreenChanged;
        }

        private void Start()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            buildLabel = BuildLabel.Read().DisplayLabel;
            shade = MakeShade();
            OnScreenChanged(Flow.Current);
        }

        // Each screen change fades its page in and puts focus back on the entry that opened it.
        private void OnScreenChanged(MenuScreen screen)
        {
            int focus = screen == MenuScreen.MainMenu ? (shown == MenuScreen.Settings ? 4 : shown == MenuScreen.Controls ? 5 : 0) : 0;
            shown = screen;
            pageOpenedAt = Time.unscaledTime;
            nav.Reset(focus);
        }

        private void OnDestroy()
        {
            if (shade != null) Destroy(shade);
        }

        private void Update()
        {
            if (IsLeaving)
            {
                if (Time.unscaledTime - leavingAt >= LeaveFadeSeconds) FinishLeaving();
                return;
            }
            if (!Flow.InMainMenu) return;
            nav.Poll();
            if (nav.BackPressed) Flow.Back();
        }

        // ---------- Actions (public for play-mode checks) ----------

        public void Play() => Leave(MarshLaunch.Request.QuickPlay);

        public void Browse() => Leave(MarshLaunch.Request.Browse);

        /// <summary>Opens the PvP arena: its own scene, with no lineage, saves or Eco-Points.</summary>
        public void Arena()
        {
            if (IsLeaving || Flow.Current != MenuScreen.MainMenu) return;
            leavingToArena = true;
            leavingToEditor = false;
            leavingAt = Time.unscaledTime;
        }

        /// <summary>Opens the sandbox Creature Editor (every part unlocked; builds save under persistentDataPath/Creatures).</summary>
        public void Customize()
        {
            if (IsLeaving || Flow.Current != MenuScreen.MainMenu) return;
            leavingToEditor = true;
            leavingToArena = false;
            leavingAt = Time.unscaledTime;
        }

        public void Quit()
        {
            quitting = true;
            leavingAt = Time.unscaledTime;
        }

        private void Leave(MarshLaunch.Request request)
        {
            if (IsLeaving || Flow.Current != MenuScreen.MainMenu) return;
            leavingWith = request;
            leavingToArena = false;
            leavingToEditor = false;
            leavingAt = Time.unscaledTime;
        }

        private void FinishLeaving()
        {
            leavingAt = -1f;
            if (quitting)
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
                return;
            }
            if (leavingToEditor)
            {
                // The menu stays the current screen: the editor is a side room, and Back to Menu returns here.
                SceneManager.LoadScene(CreatureEditorScreen.SceneName);
                return;
            }
            if (leavingToArena)
            {
                GameSession.Instance.Screens.Play(false, false);
                SceneManager.LoadScene(GameSession.ArenaScene);
                return;
            }
            // Decided as the menu closes: a pending recap, then Species Select and the loadout page, then the marsh.
            GameSession.Instance.PlayFromMenu();
            MarshLaunch.Ask(leavingWith);
            SceneManager.LoadScene(marshScene);
        }

        // ---------- Drawing ----------

        private void OnGUI()
        {
            UiTheme.Begin();
            GUI.depth = 0;
            DrawBackdrop();

            ScreenFlow flow = Flow;
            if (flow.InMainMenu)
            {
                Color old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, UiWidgets.FadeIn(pageOpenedAt));
                nav.BeginPass();
                switch (flow.Current)
                {
                    case MenuScreen.Settings:
                        if (settingsView.Draw(nav, LeftPanel(SettingsView.PanelHeight))) flow.Back();
                        break;
                    case MenuScreen.Controls:
                        if (controlsView.Draw(nav, LeftPanel(ControlsView.PanelHeight))) flow.Back();
                        break;
                    default:
                        DrawMain();
                        break;
                }
                nav.EndPass();
                GUI.color = old;
            }

            float margin = UiTheme.S(28f);
            UiTheme.Label(new Rect(margin, Screen.height - margin - UiTheme.S(28f), Screen.width - margin * 2f, UiTheme.S(20f)),
                buildLabel, UiTheme.SmallRight, UiTheme.Muted);

            if (IsLeaving)
            {
                float t = Mathf.Clamp01((Time.unscaledTime - leavingAt) / LeaveFadeSeconds);
                UiTheme.Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(UiTheme.Ink.r, UiTheme.Ink.g, UiTheme.Ink.b, t));
            }
        }

        private void DrawMain()
        {
            float x = LeftMargin;
            float width = UiTheme.S(380f);
            float itemHeight = UiTheme.S(54f);
            float gap = UiTheme.S(4f);
            const int items = 7;
            float blockHeight = UiTheme.S(24f + 76f + 56f) + items * (itemHeight + gap);
            float y = Mathf.Max(UiTheme.S(60f), (Screen.height - blockHeight) * 0.5f);

            GUI.Label(new Rect(x, y, UiTheme.S(600f), UiTheme.S(20f)), "FIRST EDITION", UiTheme.Eyebrow);
            y += UiTheme.S(24f);
            GUI.Label(new Rect(x - UiTheme.S(3f), y, UiTheme.S(900f), UiTheme.S(76f)), "Dragonfly Hunter", UiTheme.Title);
            y += UiTheme.S(76f + 56f);

            var item = new Rect(x - UiTheme.S(22f), y, width, itemHeight);
            if (UiWidgets.MenuItem(nav, item, "Play")) Play();
            item.y += itemHeight + gap;
            if (UiWidgets.MenuItem(nav, item, "Arena")) Arena();
            item.y += itemHeight + gap;
            if (UiWidgets.MenuItem(nav, item, "Browse Marshes")) Browse();
            item.y += itemHeight + gap;
            if (UiWidgets.MenuItem(nav, item, "Customize")) Customize();
            item.y += itemHeight + gap;
            if (UiWidgets.MenuItem(nav, item, "Settings")) Flow.OpenSettings();
            item.y += itemHeight + gap;
            if (UiWidgets.MenuItem(nav, item, "Controls")) Flow.OpenControls();
            item.y += itemHeight + gap;
            if (UiWidgets.MenuItem(nav, item, "Quit")) Quit();
        }

        private static float LeftMargin => Mathf.Max(UiTheme.S(48f), Screen.width * 0.075f);

        private static Rect LeftPanel(float height)
        {
            float width = Mathf.Min(UiTheme.S(760f), Screen.width - LeftMargin * 2f);
            height = Mathf.Min(height, Screen.height - UiTheme.S(80f));
            var rect = new Rect(LeftMargin - UiTheme.S(40f), (Screen.height - height) * 0.5f, width, height);
            UiWidgets.Panel(rect);
            return rect;
        }

        /// <summary>The blurred marsh, drifting very slowly, with a darker left side behind the menu.</summary>
        private void DrawBackdrop()
        {
            var screen = new Rect(0f, 0f, Screen.width, Screen.height);
            UiTheme.Fill(screen, UiTheme.Ink);
            if (Event.current.type != EventType.Repaint) return;
            if (backdrop != null)
            {
                float phase = driftSeconds > 0f ? Time.unscaledTime / driftSeconds * Mathf.PI * 2f : 0f;
                float zoom = 1.06f + 0.015f * Mathf.Sin(phase * 0.5f);
                float w = Screen.width * zoom;
                float h = Screen.height * zoom;
                float dx = (w - Screen.width) * (0.5f + 0.4f * Mathf.Sin(phase));
                float dy = (h - Screen.height) * (0.5f + 0.3f * Mathf.Cos(phase * 0.7f));
                GUI.DrawTexture(new Rect(-dx, -dy, w, h), backdrop, ScaleMode.ScaleAndCrop);
            }
            if (shade != null) GUI.DrawTexture(screen, shade, ScaleMode.StretchToFill);
        }

        /// <summary>A horizontal gradient: deep ink on the left (behind the menu) fading to a light veil on the right.</summary>
        private static Texture2D MakeShade()
        {
            const int width = 256;
            var tex = new Texture2D(width, 1, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
            };
            Color ink = UiTheme.Ink;
            for (int x = 0; x < width; x++)
            {
                float t = x / (width - 1f);
                float alpha = Mathf.Lerp(0.88f, 0.35f, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 1.6f)));
                tex.SetPixel(x, 0, new Color(ink.r, ink.g, ink.b, alpha));
            }
            tex.Apply(false, true);
            return tex;
        }
    }
}
