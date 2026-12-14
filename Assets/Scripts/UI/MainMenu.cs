using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// The first scene: a softly blurred, darkened view of the marsh with a left-aligned menu. Play runs Quick Play and
    /// Browse Marshes opens the marsh browser; both load the marsh and hand the request to its online panel
    /// (<see cref="MarshLaunch"/>), which runs it once sign-in finishes. Settings and Controls open in place.
    /// The build label sits in the bottom-right corner.
    /// </summary>
    public sealed class MainMenu : MonoBehaviour
    {
        public enum Page { Main, Settings, Controls }

        [Tooltip("Blurred still of the marsh, made by the main menu builder.")]
        [SerializeField] private Texture2D backdrop;
        [SerializeField] private string marshScene = GameSession.AdultScene;
        [Tooltip("Seconds for one slow drift of the backdrop.")]
        [SerializeField] private float driftSeconds = 60f;

        private const float LeaveFadeSeconds = 0.3f;

        private readonly UiNav nav = new UiNav();
        private readonly SettingsView settingsView = new SettingsView();
        private readonly ControlsView controlsView = new ControlsView();
        private Page page;
        private float pageOpenedAt;
        private float leavingAt = -1f;
        private MarshLaunch.Request leavingWith;
        private bool quitting;
        private string buildLabel = "";
        private Texture2D shade;

        public Page CurrentPage => page;
        public bool IsLeaving => leavingAt >= 0f;
        public SettingsView Settings => settingsView;

        private void Start()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            buildLabel = BuildLabel.Read().DisplayLabel;
            shade = MakeShade();
            Open(Page.Main);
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
            nav.Poll();
            if (nav.BackPressed && page != Page.Main) Open(Page.Main);
        }

        // ---------- Actions (public for play-mode checks) ----------

        public void Play() => Leave(MarshLaunch.Request.QuickPlay);

        public void Browse() => Leave(MarshLaunch.Request.Browse);

        public void Open(Page next)
        {
            int focus = page == Page.Settings ? 2 : page == Page.Controls ? 3 : 0;
            page = next;
            pageOpenedAt = Time.unscaledTime;
            nav.Reset(next == Page.Main ? focus : 0);
        }

        public void Quit()
        {
            quitting = true;
            leavingAt = Time.unscaledTime;
        }

        private void Leave(MarshLaunch.Request request)
        {
            leavingWith = request;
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
            MarshLaunch.Ask(leavingWith);
            SceneManager.LoadScene(marshScene);
        }

        // ---------- Drawing ----------

        private void OnGUI()
        {
            UiTheme.Begin();
            GUI.depth = 0;
            DrawBackdrop();

            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, UiWidgets.FadeIn(pageOpenedAt));
            nav.BeginPass();
            switch (page)
            {
                case Page.Main: DrawMain(); break;
                case Page.Settings:
                    if (settingsView.Draw(nav, LeftPanel(SettingsView.PanelHeight))) Open(Page.Main);
                    break;
                default:
                    if (controlsView.Draw(nav, LeftPanel(ControlsView.PanelHeight))) Open(Page.Main);
                    break;
            }
            nav.EndPass();
            GUI.color = old;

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
            const int items = 5;
            float blockHeight = UiTheme.S(24f + 76f + 56f) + items * (itemHeight + gap);
            float y = Mathf.Max(UiTheme.S(60f), (Screen.height - blockHeight) * 0.5f);

            GUI.Label(new Rect(x, y, UiTheme.S(600f), UiTheme.S(20f)), "FIRST EDITION", UiTheme.Eyebrow);
            y += UiTheme.S(24f);
            GUI.Label(new Rect(x - UiTheme.S(3f), y, UiTheme.S(900f), UiTheme.S(76f)), "Dragonfly Hunter", UiTheme.Title);
            y += UiTheme.S(76f + 56f);

            var item = new Rect(x - UiTheme.S(22f), y, width, itemHeight);
            if (UiWidgets.MenuItem(nav, item, "Play")) Play();
            item.y += itemHeight + gap;
            if (UiWidgets.MenuItem(nav, item, "Browse Marshes")) Browse();
            item.y += itemHeight + gap;
            if (UiWidgets.MenuItem(nav, item, "Settings")) Open(Page.Settings);
            item.y += itemHeight + gap;
            if (UiWidgets.MenuItem(nav, item, "Controls")) Open(Page.Controls);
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
