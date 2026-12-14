using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using DragonflyHunter.Nymph;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// The in-game menu on Esc (or gamepad Start while playing): Resume, Settings, Controls, Report a bug, Leave Marsh.
    /// Report a bug bundles the playtest logs (<see cref="PlaytestProbe.CreateReport"/>) and opens the folder.
    /// Offline it pauses time; in an online marsh the world keeps running, so it only takes over the controls.
    /// It does not open over the death, evolution or perk screens, or Species Select (they own the screen then).
    /// Leaving loads the main menu; the marsh's online panel leaves the session as it unloads.
    /// Created automatically and kept across scene loads.
    /// </summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        public const string MenuScene = "MainMenu";

        public enum Page { Main, Settings, Controls }

        private const float LeaveFadeSeconds = 0.3f;

        private static PauseMenu instance;

        private readonly UiNav nav = new UiNav();
        private readonly SettingsView settingsView = new SettingsView();
        private readonly ControlsView controlsView = new ControlsView();
        private bool open;
        private bool pausedTime;
        private Page page;
        private float pageOpenedAt;
        private float leavingAt = -1f;
        private string reportStatus = "";
        private float reportAt = -100f;

        /// <summary>The last Report a bug result, for play-mode checks.</summary>
        public FeedbackResult LastReport { get; private set; }

        /// <summary>True while the pause menu is on screen.</summary>
        public static bool IsOpen => instance != null && instance.open;

        public static PauseMenu Instance => instance;

        public Page CurrentPage => page;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (instance != null) return;
            var go = new GameObject("PauseMenu");
            DontDestroyOnLoad(go);
            go.AddComponent<PauseMenu>();
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }
            instance = this;
            SceneManager.sceneLoaded += OnSceneLoaded;
        }

        private void OnDestroy()
        {
            if (instance != this) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (open) Close();
            instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (open) Close();
            leavingAt = -1f;
        }

        private static bool InMenuScene => SceneManager.GetActiveScene().name == MenuScene;

        /// <summary>Only over live play: not on the main menu, and not while another screen owns the game.</summary>
        private static bool CanOpen => !InMenuScene && GameSession.Exists && !GameSession.GameplayPaused;

        private static bool OpenPressed =>
            (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);

        private void Update()
        {
            if (leavingAt >= 0f)
            {
                if (Time.unscaledTime - leavingAt >= LeaveFadeSeconds) FinishLeaving();
                return;
            }
            if (!open)
            {
                if (OpenPressed && CanOpen) Open();
                return;
            }

            // A death or a molt that lands while the menu is open (online, time keeps running) takes the screen.
            if (!CanOpen)
            {
                Close();
                return;
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            nav.Poll();
            if (!nav.BackPressed) return;
            if (page == Page.Main) Close();
            else Show(Page.Main);
        }

        // ---------- Actions (public for play-mode checks) ----------

        public void Open()
        {
            open = true;
            FlightInput.Suppressed = true;
            NymphInput.Suppressed = true;
            pausedTime = !NetSession.IsActive;
            if (pausedTime) Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            page = Page.Main;
            pageOpenedAt = Time.unscaledTime;
            nav.Reset();
        }

        /// <summary>Resume. The flight camera takes the mouse again on the next click, as after Esc before.</summary>
        public void Close()
        {
            open = false;
            FlightInput.Suppressed = false;
            NymphInput.Suppressed = false;
            if (pausedTime) Time.timeScale = 1f;
            pausedTime = false;
        }

        public void Show(Page next)
        {
            int focus = page == Page.Settings ? 1 : page == Page.Controls ? 2 : 0;
            page = next;
            pageOpenedAt = Time.unscaledTime;
            nav.Reset(next == Page.Main ? focus : 0);
        }

        public void LeaveMarsh() => leavingAt = Time.unscaledTime;

        /// <summary>Builds the feedback bundle (logs, errors, system summary) and opens its folder.</summary>
        public void ReportBug()
        {
            LastReport = PlaytestProbe.CreateReport(null);
            reportAt = Time.unscaledTime;
            if (LastReport == null) reportStatus = "Logging is off, so there is nothing to report.";
            else if (LastReport.Succeeded) reportStatus = "Report saved. Send the zip next to the folder that opened.";
            else if (!string.IsNullOrEmpty(LastReport.FolderPath)) reportStatus = "Report folder saved, but the zip failed.";
            else reportStatus = "Couldn't save the report.";
        }

        private void FinishLeaving()
        {
            leavingAt = -1f;
            Close();
            Time.timeScale = 1f;
            SceneManager.LoadScene(MenuScene);
        }

        // ---------- Drawing ----------

        private void OnGUI()
        {
            if (!open && leavingAt < 0f) return;
            UiTheme.Begin();
            GUI.depth = -90; // above the HUDs, run screens and the marsh panel

            if (open)
            {
                UiTheme.Dim(0.6f);
                Color old = GUI.color;
                GUI.color = new Color(1f, 1f, 1f, UiWidgets.FadeIn(pageOpenedAt));
                nav.BeginPass();
                switch (page)
                {
                    case Page.Main: DrawMain(); break;
                    case Page.Settings:
                        if (settingsView.Draw(nav, LeftPanel(SettingsView.PanelHeight))) Show(Page.Main);
                        break;
                    default:
                        if (controlsView.Draw(nav, LeftPanel(ControlsView.PanelHeight))) Show(Page.Main);
                        break;
                }
                nav.EndPass();
                GUI.color = old;
            }

            if (leavingAt >= 0f)
            {
                float t = Mathf.Clamp01((Time.unscaledTime - leavingAt) / LeaveFadeSeconds);
                UiTheme.Fill(new Rect(0f, 0f, Screen.width, Screen.height), new Color(UiTheme.Ink.r, UiTheme.Ink.g, UiTheme.Ink.b, t));
            }
        }

        private void DrawMain()
        {
            bool online = NetSession.IsActive;
            float itemHeight = UiTheme.S(54f);
            float gap = UiTheme.S(4f);
            bool showReport = reportStatus.Length > 0 && Time.unscaledTime - reportAt < 8f;
            float height = UiTheme.S(40f + 44f + (online ? 34f : 0f) + 32f + 40f + (showReport ? 34f : 0f)) + 5 * (itemHeight + gap);
            Rect panel = LeftPanel(height);
            float pad = UiTheme.S(40f);
            float x = panel.x + pad;
            float y = panel.y + pad;

            GUI.Label(new Rect(x, y, panel.width - pad * 2f, UiTheme.S(40f)), online ? "Menu" : "Paused", UiTheme.Heading);
            y += UiTheme.S(44f);
            if (online)
            {
                GUI.Label(new Rect(x, y, panel.width - pad * 2f, UiTheme.S(24f)), "The marsh keeps running while you are online.", UiTheme.Muted16);
                y += UiTheme.S(34f);
            }
            y += UiTheme.S(32f);

            var item = new Rect(x - UiTheme.S(22f), y, panel.width - pad * 2f + UiTheme.S(22f), itemHeight);
            if (UiWidgets.MenuItem(nav, item, "Resume")) Close();
            item.y += itemHeight + gap;
            if (UiWidgets.MenuItem(nav, item, "Settings")) Show(Page.Settings);
            item.y += itemHeight + gap;
            if (UiWidgets.MenuItem(nav, item, "Controls")) Show(Page.Controls);
            item.y += itemHeight + gap;
            if (UiWidgets.MenuItem(nav, item, "Report a bug")) ReportBug();
            item.y += itemHeight + gap;
            if (UiWidgets.MenuItem(nav, item, "Leave Marsh")) LeaveMarsh();
            if (showReport)
            {
                GUI.Label(new Rect(x, item.yMax + UiTheme.S(10f), panel.width - pad * 2f, UiTheme.S(24f)), reportStatus, UiTheme.Muted16);
            }
        }

        private static Rect LeftPanel(float height)
        {
            float margin = Mathf.Max(UiTheme.S(48f), Screen.width * 0.075f);
            bool narrow = height < UiTheme.S(500f);
            float width = Mathf.Min(UiTheme.S(narrow ? 440f : 760f), Screen.width - margin * 2f);
            height = Mathf.Min(height, Screen.height - UiTheme.S(80f));
            var rect = new Rect(margin - UiTheme.S(40f), (Screen.height - height) * 0.5f, width, height);
            UiWidgets.Panel(rect);
            return rect;
        }
    }
}
