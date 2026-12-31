using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// Screens shared by every scene, drawn over the HUDs: the short recap card after a life ends (death or eggs laid),
    /// the rare catch callout, and the shield flash.
    /// The recap draws only while <see cref="ScreenFlow"/> says it is the screen up. Created automatically and kept
    /// across scene loads. IMGUI so the cards need no scene wiring.
    /// </summary>
    public class RunScreens : MonoBehaviour
    {
        private const float RareCatchToastSeconds = 2.3f;
        // Right of the middle, across from the territory badge: the middle is the dive warning's and a timed run's clock's,
        // and the marsh panel has the right corner. The width still clears that panel on a 16:10 screen.
        private const float ToastFromMiddle = 200f;
        private const float ToastWidth = 320f;
        private const float ToastHeight = 44f;
        /// <summary>Continue is dead this long after the recap opens, so a key mashed in flight cannot skip it.</summary>
        private const float RecapGuardSeconds = 0.6f;
        /// <summary>The most one frame adds to the recap's time on screen: a scene loading behind it must not use up the guard unseen.</summary>
        private const float RecapMaxFrameSeconds = 0.05f;

        private GUIStyle title;
        private GUIStyle toastStyle;
        private bool listening;
        private string toastText;
        private float toastUntil;
        private readonly UiNav recapNav = new UiNav();
        // Seconds the recap has been on screen, or below 0 while it is not up.
        private float recapShownFor = -1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("RunScreens");
            go.AddComponent<RunScreens>();
            DontDestroyOnLoad(go);
        }

        private void Update()
        {
            TrackRecapScreen();
            if (listening || !GameSession.Exists) return;
            GameSession.Instance.RareCaught += HandleRareCaught;
            listening = true;
        }

        private void OnDestroy()
        {
            if (!listening || !GameSession.Exists) return;
            GameSession.Instance.RareCaught -= HandleRareCaught;
            listening = false;
        }

        private void OnGUI()
        {
            if (!GameSession.Exists) return;
            GameSession session = GameSession.Instance;
            if (session.IsTransitioning) return;

            UiTheme.Begin();
            GUI.depth = -50; // above scene HUDs, below the fade
            MakeStyles();

            RunState run = RunState.Instance;
            if (session.Screens.Current == MenuScreen.Recap) DrawRecap(session);

            if (run != null && Time.unscaledTime - run.LastShieldTime < 1.5f) DrawShieldFlash(run);
            DrawRareCatchToast();
        }

        // ---------- Recap ----------

        private bool RecapReady => recapShownFor >= RecapGuardSeconds;

        /// <summary>
        /// Fades the recap card in from when it appears. Its keys are read only once the guard has passed, and every one of
        /// them counts on the frame it goes down, so a key still held from the flight does nothing until pressed again.
        /// </summary>
        private void TrackRecapScreen()
        {
            bool up = GameSession.Exists && GameSession.Instance.Screens.Current == MenuScreen.Recap && !GameSession.Instance.IsTransitioning;
            if (!up)
            {
                recapShownFor = -1f;
                return;
            }
            if (recapShownFor < 0f)
            {
                recapShownFor = 0f;
                recapNav.Reset();
            }
            else
            {
                recapShownFor += Mathf.Min(Time.unscaledDeltaTime, RecapMaxFrameSeconds);
            }
            if (!RecapReady) return;
            recapNav.Poll();
            if (CommonInput.RestartPressed) GameSession.Instance.ContinueFromRecap();
        }

        /// <summary>
        /// The card for the life that just ended, one line per fact, with the button (or R) that continues. A death is the
        /// end of the lineage, so its card is an epitaph and its button starts from nothing; eggs laid hatch the next
        /// generation. What outlives the life comes last: the bloodline, and the morph this life unlocked. A line the life
        /// has no answer for (a recap saved before these were tracked) is left out. What happens next is <see cref="GameSession.ContinueFromRecap"/>'s call.
        /// </summary>
        private void DrawRecap(GameSession session)
        {
            UiTheme.Dim(0.62f);
            LifeRecap recap = session.PendingRecap;
            float shownAt = Time.unscaledTime - Mathf.Max(0f, recapShownFor);
            bool died = recap.LineageEnded;
            bool hasCause = died && !string.IsNullOrEmpty(recap.Cause);
            bool hasLife = !string.IsNullOrEmpty(recap.Species);
            BloodlineProgress bloodline = session.Bloodline;
            MorphDefinition morph = recap.BloodlineEarned ? bloodline.LastUnlocked : null;
            float row = UiTheme.S(34f);
            int rows = 3 + (hasLife ? 4 : 0) + (recap.TerritoryHeld ? 1 : 0) + (hasCause ? 1 : 0) + (morph != null ? 1 : 0);

            float pad = UiTheme.S(40f);
            float buttonHeight = UiTheme.S(50f);
            float width = Mathf.Min(UiTheme.S(520f), Screen.width - UiTheme.S(80f));
            float height = pad * 2f + UiTheme.S(22f + 44f + 28f) + rows * row + UiTheme.S(24f) + buttonHeight;
            var card = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);

            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, UiWidgets.FadeIn(shownAt, 0.3f));
            UiWidgets.Panel(card);
            UiTheme.Fill(new Rect(card.x + UiTheme.S(12f), card.y, card.width - UiTheme.S(24f), UiTheme.S(3f)), died ? UiTheme.Danger : UiTheme.Accent);
            float x = card.x + pad;
            float w = card.width - pad * 2f;
            float y = card.y + pad;

            GUI.Label(new Rect(x, y, w, UiTheme.S(20f)), "GENERATION " + recap.Generation, UiTheme.Small);
            y += UiTheme.S(22f);
            GUI.Label(new Rect(x, y, w, UiTheme.S(40f)), died ? "Life ended" : "Generation complete", UiTheme.Heading);
            y += UiTheme.S(44f);
            UiTheme.Divider(x, y + UiTheme.S(8f), w);
            y += UiTheme.S(28f);

            if (hasLife)
            {
                RecapRow(x, ref y, w, row, "Species", recap.Species, UiTheme.Text);
                RecapRow(x, ref y, w, row, "Stage reached", recap.PeakStage, UiTheme.Text);
                RecapRow(x, ref y, w, row, "Intercept kills", recap.InterceptKills.ToString(), UiTheme.Text);
                RecapRow(x, ref y, w, row, "Longest kill streak", recap.LongestStreak.ToString(), UiTheme.Text);
            }
            if (recap.TerritoryHeld) RecapRow(x, ref y, w, row, "Apex territory", "Defended", UiTheme.Accent);
            RecapRow(x, ref y, w, row, "Bug kills", recap.Hunts.ToString(), UiTheme.Text);
            RecapRow(x, ref y, w, row, "Time survived", Clock(recap.SecondsAlive), UiTheme.Text);
            if (hasCause) RecapRow(x, ref y, w, row, "Cause of death", recap.Cause, UiTheme.Danger);
            string count = bloodline.BloodlineCount.ToString();
            RecapRow(x, ref y, w, row, "Bloodline", recap.BloodlineEarned ? count + "  (+1)" : count, recap.BloodlineEarned ? UiTheme.Accent : UiTheme.Text);
            if (morph != null) RecapRow(x, ref y, w, row, "New morph unlocked", morph.Name, UiTheme.Accent);

            bool proceed = RecapButton(new Rect(x, card.yMax - pad - buttonHeight, w, buttonHeight), died ? "Hatch New Life" : "Continue");
            GUI.color = old;
            if (proceed) session.ContinueFromRecap();
        }

        private static void RecapRow(float x, ref float y, float width, float height, string name, string value, Color color)
        {
            UiTheme.Label(new Rect(x, y, width, height), name, UiTheme.Body, UiTheme.Muted);
            UiTheme.Label(new Rect(x, y, width, height), value, UiTheme.BodyRight, color);
            y += height;
        }

        private static string Clock(int seconds) => $"{seconds / 60}:{seconds % 60:00}";

        /// <summary>The card's one button, with its R key cap. True on the press.</summary>
        private bool RecapButton(Rect continueRect, string text)
        {
            recapNav.BeginPass();
            bool proceed = UiWidgets.Button(recapNav, continueRect, text, RecapReady, true);
            recapNav.EndPass();
            UiWidgets.KeyCaps(continueRect.xMax - UiTheme.S(48f), continueRect.y + (continueRect.height - UiTheme.S(28f)) * 0.5f, new[] { "R" }, UiTheme.S(28f));
            return proceed;
        }

        // ---------- Pieces ----------

        private void HandleRareCaught(string species)
        {
            toastText = "RARE CATCH: " + species;
            toastUntil = Time.unscaledTime + RareCatchToastSeconds;
        }

        private void DrawRareCatchToast()
        {
            if (string.IsNullOrEmpty(toastText) || Time.unscaledTime >= toastUntil) return;

            float remain = toastUntil - Time.unscaledTime;
            float alpha = remain < 0.45f ? remain / 0.45f : 1f;
            float width = UiTheme.S(ToastWidth);
            float height = UiTheme.S(ToastHeight);
            float x = Screen.width * 0.5f + UiTheme.S(ToastFromMiddle);
            float y = UiTheme.S(12f);
            float padding = UiTheme.S(12f);
            float edge = UiTheme.S(3f);
            toastStyle.fontSize = UiTheme.TextSize(16f);

            int previousDepth = GUI.depth;
            Color previous = GUI.color;
            GUI.depth = -80;

            GUI.color = new Color(0.05f, 0.07f, 0.04f, 0.82f * alpha);
            GUI.DrawTexture(new Rect(x - edge, y - edge, width + edge * 2f, height + edge * 2f), Texture2D.whiteTexture);
            GUI.color = new Color(0.45f, 0.62f, 0.32f, 0.92f * alpha);
            GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture);
            GUI.color = new Color(0.95f, 0.98f, 0.9f, alpha);
            GUI.Label(new Rect(x + padding, y, width - padding * 2f, height), toastText, toastStyle);

            GUI.color = previous;
            GUI.depth = previousDepth;
        }

        private void DrawShieldFlash(RunState run)
        {
            Color old = GUI.color;
            GUI.color = new Color(0.6f, 0.9f, 1f);
            bool husk = Traits.HasHook(MutationHook.MoltHusk);
            string saved = husk
                ? $"The husk bursts. Predators reel!  ({run.ShieldsLeft} left)"
                : $"Your exoskeleton saved you!  ({run.ShieldsLeft} left)";
            GUI.Label(new Rect(0, Screen.height * 0.27f, Screen.width, UiTheme.S(50f)), saved, title);
            GUI.color = old;
        }

        private void MakeStyles()
        {
            title ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            title.fontSize = UiTheme.TextSize(34f);
            toastStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
            };
        }
    }
}
