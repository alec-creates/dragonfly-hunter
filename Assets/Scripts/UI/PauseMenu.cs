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
    /// The in-game menu on Esc (or gamepad Start while playing): Resume, Settings, Controls, Report a bug, Abandon Run
    /// (marsh only, <see cref="RunAbandon"/>), Leave Marsh.
    /// Report a bug bundles the playtest logs (<see cref="PlaytestProbe.CreateReport"/>) and opens the folder.
    /// Leave Marsh asks once more while a life would be lost by it.
    /// Abandon Run ends the life like a death; the recap then replaces this menu.
    /// Offline (an offline mantis's private host included) it pauses time; in an online marsh the world keeps running, so it only takes over the controls.
    /// It opens only when <see cref="ScreenFlow"/> has no other screen up, so never over the recap or Species Select.
    /// Leaving loads the main menu; the marsh's online panel leaves the session as it unloads.
    /// Created automatically and kept across scene loads.
    /// </summary>
    public sealed class PauseMenu : MonoBehaviour
    {
        private const float LeaveFadeSeconds = 0.3f;

        private static PauseMenu instance;

        private readonly UiNav nav = new UiNav();
        private readonly SettingsView settingsView = new SettingsView();
        private readonly ControlsView controlsView = new ControlsView();
        private bool held;
        private bool pausedTime;
        private bool confirmingLeave;
        private MenuScreen shown;
        private float pageOpenedAt;
        private float leavingAt = -1f;
        private string reportStatus = "";
        private float reportAt = -100f;

        /// <summary>The last Report a bug result, for play-mode checks.</summary>
        public FeedbackResult LastReport { get; private set; }

        /// <summary>True while the pause menu is on screen.</summary>
        public static bool IsOpen => instance != null && GameSession.Exists && GameSession.Instance.Screens.InPause;

        public static PauseMenu Instance => instance;

        private static ScreenFlow Flow => GameSession.Instance.Screens;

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
            Flow.Changed += OnScreenChanged;
        }

        private void OnDestroy()
        {
            if (instance != this) return;
            SceneManager.sceneLoaded -= OnSceneLoaded;
            if (GameSession.Exists) Flow.Changed -= OnScreenChanged;
            if (held) Release();
            instance = null;
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (GameSession.Exists) ClosePause();
            leavingAt = -1f;
        }

        private static bool InMenuScene => SceneManager.GetActiveScene().name == GameSession.MenuScene;

        /// <summary>Only over live play: not on the main menu, and not while another screen owns the game.</summary>
        private static bool CanOpen =>
            !InMenuScene && GameSession.Exists && Flow.Current == MenuScreen.None && !GameSession.GameplayPaused;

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
            if (!GameSession.Exists) return;
            ScreenFlow flow = Flow;
            if (!flow.InPause)
            {
                if (OpenPressed && CanOpen) flow.OpenPause();
                return;
            }

            // A fade that starts while the menu is open (online, time keeps running) takes the screen.
            // A death does too: the recap replaces Pause in ScreenFlow, which releases the hold in OnScreenChanged.
            if (GameSession.GameplayPaused)
            {
                ClosePause();
                return;
            }
            if (pausedTime && NetSession.IsShared)
            {
                // A join that was under way when the menu opened came through.
                pausedTime = false;
                Time.timeScale = 1f;
            }
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            nav.Poll();
            if (!nav.BackPressed) return;
            if (confirmingLeave) CancelLeave();
            else flow.Back();
        }

        // ---------- Actions (public for play-mode checks) ----------

        /// <summary>Leave Marsh: fades out, then loads the main menu.</summary>
        public void LeaveMarsh()
        {
            if (leavingAt >= 0f || !Flow.LeaveMarsh()) return;
            leavingAt = Time.unscaledTime;
        }

        /// <summary>True when the menu lists Abandon Run: the live marsh, not the Arena.</summary>
        public static bool OffersAbandon =>
            GameSession.Exists && RunAbandon.IsOffered(SceneManager.GetActiveScene().name, GameSession.Instance.InArena);

        /// <summary>
        /// Abandon Run: ends the life (<see cref="RunState.Abandon"/>). The recap takes over from
        /// this menu, then Species Select. Returns false when nothing was ended.
        /// </summary>
        public bool AbandonRun()
        {
            if (leavingAt >= 0f || !Flow.InPause || !GameSession.Exists) return false;
            return LifeAtStake && RunState.Instance.Abandon();
        }

        /// <summary>A marsh life is under way, which abandoning or leaving throws away.</summary>
        private static bool LifeAtStake
        {
            get
            {
                RunState run = RunState.Instance;
                return run != null && GameSession.Exists && RunAbandon.CanAbandon(SceneManager.GetActiveScene().name,
                    GameSession.Instance.InArena, run.IsDead, GameSession.Instance.GenerationComplete);
            }
        }

        private void AskToLeave()
        {
            if (!LifeAtStake)
            {
                LeaveMarsh();
                return;
            }
            confirmingLeave = true;
            nav.Reset(0);
        }

        private void CancelLeave()
        {
            confirmingLeave = false;
            nav.Reset(OffersAbandon ? 5 : 4);
        }

        // Settings and Controls sit on top of Pause, so backing out twice resumes play.
        private static void ClosePause()
        {
            ScreenFlow flow = Flow;
            while (flow.InPause && flow.Back()) { }
        }

        // Pause holds the game (time offline, input always) only while one of its pages is up, whichever way it closes.
        private void OnScreenChanged(MenuScreen screen)
        {
            bool pauseUp = Flow.InPause;
            if (pauseUp && !held) Hold();
            else if (!pauseUp && held) Release();

            int focus = screen == MenuScreen.Pause ? (shown == MenuScreen.Settings ? 1 : shown == MenuScreen.Controls ? 2 : 0) : 0;
            shown = screen;
            confirmingLeave = false;
            pageOpenedAt = Time.unscaledTime;
            nav.Reset(focus);
        }

        private void Hold()
        {
            held = true;
            FlightInput.Suppressed = true;
            NymphInput.Suppressed = true;
            pausedTime = !NetSession.IsShared;
            if (pausedTime) Time.timeScale = 0f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        /// <summary>Resume. The flight camera takes the mouse again on the next click, as after Esc before.</summary>
        private void Release()
        {
            held = false;
            FlightInput.Suppressed = false;
            NymphInput.Suppressed = false;
            if (pausedTime) Time.timeScale = 1f;
            pausedTime = false;
        }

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
            Time.timeScale = 1f;
            SceneManager.LoadScene(GameSession.MenuScene);
        }

        // ---------- Drawing ----------

        private void OnGUI()
        {
            if (!GameSession.Exists) return;
            ScreenFlow flow = Flow;
            if (!flow.InPause && leavingAt < 0f) return;
            UiTheme.Begin();
            GUI.depth = -90; // above the HUDs, run screens and the marsh panel

            if (flow.InPause)
            {
                UiTheme.Dim(0.6f);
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
                        if (confirmingLeave) DrawLeaveConfirm();
                        else DrawMain();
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
            bool online = NetSession.IsShared;
            float itemHeight = UiTheme.S(54f);
            float gap = UiTheme.S(4f);
            bool showReport = reportStatus.Length > 0 && Time.unscaledTime - reportAt < 8f;
            bool abandon = OffersAbandon;
            int items = abandon ? 6 : 5;
            float height = UiTheme.S(40f + 44f + (online ? 34f : 0f) + 32f + 40f + (showReport ? 34f : 0f)) + items * (itemHeight + gap);
            Rect panel = LeftPanel(height);
            float pad = UiTheme.S(40f);
            float x = panel.x + pad;
            float y = panel.y + pad;

            GUI.Label(new Rect(x, y, panel.width - pad * 2f, UiTheme.S(40f)), online ? "Menu" : "Paused", UiTheme.Heading);
            y += UiTheme.S(44f);
            if (online)
            {
                GUI.Label(new Rect(x, y, panel.width - pad * 2f, UiTheme.S(24f)), GameSession.Instance.InArena ? "The match keeps running while you are here." : "The marsh keeps running while you are online.", UiTheme.Muted16);
                y += UiTheme.S(34f);
            }
            y += UiTheme.S(32f);

            var item = new Rect(x - UiTheme.S(22f), y, panel.width - pad * 2f + UiTheme.S(22f), itemHeight);
            if (UiWidgets.MenuItem(nav, item, "Resume")) Flow.Resume();
            item.y += itemHeight + gap;
            if (UiWidgets.MenuItem(nav, item, "Settings")) Flow.OpenSettings();
            item.y += itemHeight + gap;
            if (UiWidgets.MenuItem(nav, item, "Controls")) Flow.OpenControls();
            item.y += itemHeight + gap;
            if (UiWidgets.MenuItem(nav, item, "Report a bug")) ReportBug();
            item.y += itemHeight + gap;
            if (abandon)
            {
                if (UiWidgets.MenuItem(nav, item, "Abandon Run")) AbandonRun();
                item.y += itemHeight + gap;
            }
            bool arena = GameSession.Instance.InArena;
            if (UiWidgets.MenuItem(nav, item, arena ? "Leave Arena" : "Leave Marsh")) AskToLeave();
            if (showReport)
            {
                GUI.Label(new Rect(x, item.yMax + UiTheme.S(10f), panel.width - pad * 2f, UiTheme.S(24f)), reportStatus, UiTheme.Muted16);
            }
        }

        private void DrawLeaveConfirm()
        {
            float itemHeight = UiTheme.S(54f);
            float gap = UiTheme.S(4f);
            float pad = UiTheme.S(40f);
            Rect panel = LeftPanel(UiTheme.S(40f + 44f + 66f + 40f) + 2f * (itemHeight + gap));
            float x = panel.x + pad;
            float y = panel.y + pad;
            GUI.Label(new Rect(x, y, panel.width - pad * 2f, UiTheme.S(40f)), "Leave the marsh?", UiTheme.Heading);
            y += UiTheme.S(44f);
            GUI.Label(new Rect(x, y, panel.width - pad * 2f, UiTheme.S(50f)), "You are still alive. If you leave now, this life is lost.", UiTheme.Muted16);
            y += UiTheme.S(66f);

            var item = new Rect(x - UiTheme.S(22f), y, panel.width - pad * 2f + UiTheme.S(22f), itemHeight);
            if (UiWidgets.MenuItem(nav, item, "Stay")) CancelLeave();
            item.y += itemHeight + gap;
            if (UiWidgets.MenuItem(nav, item, "Leave and lose this life")) LeaveMarsh();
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
