using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// Screens shared by every scene, drawn over the HUDs: the short recap card after a life ends (death or eggs laid),
    /// the instar and emergence perk cards, the rare-gene discovery toast, and the shield flash.
    /// The recap draws only while <see cref="ScreenFlow"/> says it is the screen up. Created automatically and kept
    /// across scene loads. IMGUI so the cards need no scene wiring.
    /// </summary>
    public class RunScreens : MonoBehaviour
    {
        private const float PanelWidth = 860f;
        private const float DiscoveryToastSeconds = 4.5f;
        private const float RareCatchToastSeconds = 2.3f;

        private GUIStyle title;
        private GUIStyle quiet;
        private GUIStyle button;
        private GUIStyle toastStyle;
        private GUIStyle toastQuietStyle;
        private bool listening;
        private string toastText;
        private float toastUntil;
        private bool toastIsFirst;
        private readonly UiNav recapNav = new UiNav();
        private float recapShownAt = -1f;
        private const float CountUpSeconds = 1.2f;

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
            GameSession.Instance.OnGeneDiscovered += HandleGeneDiscovered;
            listening = true;
        }

        private void OnDestroy()
        {
            if (!listening || !GameSession.Exists) return;
            GameSession.Instance.OnGeneDiscovered -= HandleGeneDiscovered;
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
            MenuScreen screen = session.Screens.Current;
            if (screen == MenuScreen.Recap) DrawRecap(session);
            else if (screen == MenuScreen.None && session.MidRunChoiceOpen) DrawMidRunChoice(session);

            if (run != null && Time.unscaledTime - run.LastShieldTime < 1.5f) DrawShieldFlash(run);
            DrawDiscoveryToast();
        }

        // ---------- Mid-run perk card ----------

        private void DrawMidRunChoice(GameSession session)
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
            Dim(0.72f);

            bool instar = session.ChoosingInstar;
            GUILayout.BeginArea(new Rect((Screen.width - PanelWidth) / 2f, Screen.height * 0.18f, PanelWidth, Screen.height * 0.7f));
            GUILayout.Label(instar ? "Instar molt" : "Emergence", title);
            GUILayout.Label(instar
                ? "Pick one temporary perk for the rest of this generation. It is not a lineage mutation."
                : "Pick one temporary perk for this flight. It is not a lineage mutation.", quiet);
            GUILayout.Space(12);
            GUILayout.BeginHorizontal();
            int count = session.MidRunOffer.Count;
            for (int i = 0; i < count; i++)
            {
                string id = session.MidRunOffer[i];
                MidRunPerks.Definition perk = MidRunPerks.Get(id);
                if (perk == null) continue;
                if (GUILayout.Button($"{i + 1}.  {perk.Name}\n\n{perk.Description}", button, GUILayout.Width(276), GUILayout.Height(120)))
                    session.PickMidRunPerk(id);
            }
            GUILayout.EndHorizontal();
            GUILayout.Space(8);
            GUILayout.Label("Click a card, or press 1, 2, or 3.", quiet);
            GUILayout.EndArea();
        }

        // ---------- Recap ----------

        /// <summary>Starts the Eco-Points count-up when the recap card appears and polls its keys while it is up.</summary>
        private void TrackRecapScreen()
        {
            bool up = GameSession.Exists && GameSession.Instance.Screens.Current == MenuScreen.Recap && !GameSession.Instance.IsTransitioning;
            if (!up)
            {
                recapShownAt = -1f;
                return;
            }
            if (recapShownAt < 0f)
            {
                recapShownAt = Time.unscaledTime;
                recapNav.Reset();
            }
            recapNav.Poll();
        }

        /// <summary>
        /// The recap card after eggs are laid or the bug extracts (a death gets <see cref="DrawLifeEnded"/>):
        /// the Eco-Points it earned counting up, two stats, one parts-evolution line (a level, an unlock, or XP toward the next level), and the button (or R) that continues. What happens next is <see cref="GameSession.ContinueFromRecap"/>'s call.
        /// </summary>
        private void DrawRecap(GameSession session)
        {
            UiTheme.Dim(0.62f);
            LifeRecap recap = session.PendingRecap;
            float shownAt = recapShownAt >= 0f ? recapShownAt : Time.unscaledTime;
            if (recap.LineageEnded)
            {
                DrawLifeEnded(session, recap, shownAt);
                return;
            }
            bool hasProgress = !string.IsNullOrEmpty(recap.Progress);
            bool extracted = recap.Extracted;
            bool hasNewGenes = extracted && !string.IsNullOrEmpty(recap.NewGenes);

            float pad = UiTheme.S(40f);
            float buttonHeight = UiTheme.S(50f);
            float width = Mathf.Min(UiTheme.S(520f), Screen.width - UiTheme.S(80f));
            float height = pad * 2f + UiTheme.S(22f + 44f + 28f + 26f + 70f + 10f + 34f + 20f)
                           + (hasProgress ? UiTheme.S(30f) : 0f) + (extracted ? UiTheme.S(30f) : 0f) + (hasNewGenes ? UiTheme.S(30f) : 0f)
                           + buttonHeight;
            var card = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);

            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, UiWidgets.FadeIn(shownAt, 0.3f));
            UiWidgets.Panel(card);
            float x = card.x + pad;
            float w = card.width - pad * 2f;
            float y = card.y + pad;

            GUI.Label(new Rect(x, y, w, UiTheme.S(20f)), "GENERATION " + recap.Generation, UiTheme.Small);
            y += UiTheme.S(22f);
            GUI.Label(new Rect(x, y, w, UiTheme.S(40f)), extracted ? "Extracted" : "Generation complete", UiTheme.Heading);
            y += UiTheme.S(44f);
            if (extracted)
            {
                string banked = recap.SamplesBanked == 1 ? "1 Gene Sample banked" : $"{recap.SamplesBanked} Gene Samples banked";
                GUI.Label(new Rect(x, y, w, UiTheme.S(24f)), $"Out through the {recap.ExtractedVia}  \u00b7  {banked}", UiTheme.Muted16);
                y += UiTheme.S(30f);
            }
            if (hasNewGenes)
            {
                UiTheme.Label(new Rect(x, y, w, UiTheme.S(24f)), "New genes: " + recap.NewGenes, UiTheme.Muted16, UiTheme.Accent);
                y += UiTheme.S(30f);
            }
            UiTheme.Divider(x, y + UiTheme.S(12f), w);
            y += UiTheme.S(28f);

            GUI.Label(new Rect(x, y, w, UiTheme.S(20f)), "ECO-POINTS EARNED", UiTheme.Small);
            y += UiTheme.S(26f);
            GUI.Label(new Rect(x - UiTheme.S(2f), y, w, UiTheme.S(70f)), "+" + CountUp(recap.EcoPoints, shownAt), UiTheme.BigNumber);
            y += UiTheme.S(70f + 10f);

            GUI.Label(new Rect(x, y, w, UiTheme.S(24f)), $"Time alive {Clock(recap.SecondsAlive)}   \u00b7   Hunts {recap.Hunts}", UiTheme.Muted16);
            if (hasProgress)
            {
                y += UiTheme.S(30f);
                DrawProgressLine(recap, x, y, w);
            }

            bool proceed = RecapButton(new Rect(x, card.yMax - pad - buttonHeight, w, buttonHeight), "Continue");
            GUI.color = old;
            if (proceed) session.ContinueFromRecap();
        }

        /// <summary>
        /// Permadeath: the lineage is gone, so the card is this life's epitaph, one line per fact, and its button starts from
        /// nothing. A line the life has no answer for (a recap saved before these were tracked) is left out.
        /// </summary>
        private void DrawLifeEnded(GameSession session, LifeRecap recap, float shownAt)
        {
            bool hasCause = !string.IsNullOrEmpty(recap.Cause);
            bool hasLife = !string.IsNullOrEmpty(recap.Species);
            bool hasProgress = !string.IsNullOrEmpty(recap.Progress);
            float row = UiTheme.S(34f);
            int rows = 2 + (hasLife ? 4 : 0) + (recap.TerritoryHeld ? 1 : 0) + (hasCause ? 1 : 0);

            float pad = UiTheme.S(40f);
            float buttonHeight = UiTheme.S(50f);
            float width = Mathf.Min(UiTheme.S(520f), Screen.width - UiTheme.S(80f));
            float height = pad * 2f + UiTheme.S(22f + 44f + 28f) + rows * row + (hasProgress ? UiTheme.S(30f) : 0f) + UiTheme.S(24f) + buttonHeight;
            var card = new Rect((Screen.width - width) * 0.5f, (Screen.height - height) * 0.5f, width, height);

            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, UiWidgets.FadeIn(shownAt, 0.3f));
            UiWidgets.Panel(card);
            UiTheme.Fill(new Rect(card.x + UiTheme.S(12f), card.y, card.width - UiTheme.S(24f), UiTheme.S(3f)), UiTheme.Danger);
            float x = card.x + pad;
            float w = card.width - pad * 2f;
            float y = card.y + pad;

            GUI.Label(new Rect(x, y, w, UiTheme.S(20f)), "GENERATION " + recap.Generation, UiTheme.Small);
            y += UiTheme.S(22f);
            GUI.Label(new Rect(x, y, w, UiTheme.S(40f)), "Life ended", UiTheme.Heading);
            y += UiTheme.S(44f);
            UiTheme.Divider(x, y + UiTheme.S(8f), w);
            y += UiTheme.S(28f);

            if (hasLife)
            {
                RecapRow(x, ref y, w, row, "Species", recap.Species, UiTheme.Text);
                RecapRow(x, ref y, w, row, "Peak growth stage", recap.PeakStage, UiTheme.Text);
                RecapRow(x, ref y, w, row, "Intercept kills", recap.InterceptKills.ToString(), UiTheme.Text);
                RecapRow(x, ref y, w, row, "Longest kill streak", recap.LongestStreak.ToString(), UiTheme.Text);
            }
            if (recap.TerritoryHeld) RecapRow(x, ref y, w, row, "Apex territory", "Defended", UiTheme.Accent);
            RecapRow(x, ref y, w, row, "Time survived", Clock(recap.SecondsAlive), UiTheme.Text);
            if (hasCause) RecapRow(x, ref y, w, row, "Cause of death", recap.Cause, UiTheme.Danger);
            RecapRow(x, ref y, w, row, "Eco-Points earned", "+" + CountUp(recap.EcoPoints, shownAt), UiTheme.Accent);
            if (hasProgress) DrawProgressLine(recap, x, y, w);

            bool proceed = RecapButton(new Rect(x, card.yMax - pad - buttonHeight, w, buttonHeight), "Hatch New Life");
            GUI.color = old;
            if (proceed) session.ContinueFromRecap();
        }

        private static void RecapRow(float x, ref float y, float width, float height, string name, string value, Color color)
        {
            UiTheme.Label(new Rect(x, y, width, height), name, UiTheme.Body, UiTheme.Muted);
            UiTheme.Label(new Rect(x, y, width, height), value, UiTheme.BodyRight, color);
            y += height;
        }

        private static void DrawProgressLine(LifeRecap recap, float x, float y, float width)
        {
            bool unlocked = recap.Progress.EndsWith(" unlocked");
            UiTheme.Label(new Rect(x, y, width, UiTheme.S(24f)), recap.Progress, UiTheme.Muted16, unlocked ? UiTheme.Accent : UiTheme.Muted);
        }

        private static string Clock(int seconds) => $"{seconds / 60}:{seconds % 60:00}";

        /// <summary><paramref name="total"/> counting up from zero, easing out, since the card appeared.</summary>
        private static int CountUp(int total, float shownAt)
        {
            float left = 1f - Mathf.Clamp01((Time.unscaledTime - shownAt - 0.25f) / CountUpSeconds);
            return Mathf.RoundToInt(total * (1f - left * left * left));
        }

        /// <summary>The card's one button, with its R key cap. True on the press.</summary>
        private bool RecapButton(Rect continueRect, string text)
        {
            recapNav.BeginPass();
            bool proceed = UiWidgets.Button(recapNav, continueRect, text, true, true);
            recapNav.EndPass();
            UiWidgets.KeyCaps(continueRect.xMax - UiTheme.S(48f), continueRect.y + (continueRect.height - UiTheme.S(28f)) * 0.5f, new[] { "R" }, UiTheme.S(28f));
            return proceed;
        }

        // ---------- Pieces ----------

        private void HandleGeneDiscovered(GeneDiscovery discovery)
        {
            toastIsFirst = discovery.IsFirstDiscovery;
            toastText = discovery.IsFirstDiscovery
                ? $"NEW GENE UNLOCKED: {discovery.GeneName} — added to evolution pool! (+{discovery.BonusEp} EP)"
                : $"RARE CATCH: {discovery.SpeciesName} (+{discovery.BonusEp} EP)";
            toastUntil = Time.unscaledTime + (discovery.IsFirstDiscovery ? DiscoveryToastSeconds : RareCatchToastSeconds);
        }

        private void DrawDiscoveryToast()
        {
            if (string.IsNullOrEmpty(toastText) || Time.unscaledTime >= toastUntil) return;

            float remain = toastUntil - Time.unscaledTime;
            float alpha = remain < 0.45f ? remain / 0.45f : 1f;
            float width = toastIsFirst ? Mathf.Min(940f, Screen.width - 32f) : Mathf.Min(560f, Screen.width - 80f);
            float height = toastIsFirst ? 72f : 40f;
            float x = (Screen.width - width) * 0.5f;
            const float y = 16f;

            int previousDepth = GUI.depth;
            Color previous = GUI.color;
            GUI.depth = -80;

            GUI.color = toastIsFirst
                ? new Color(0.12f, 0.07f, 0.02f, 0.92f * alpha)
                : new Color(0.05f, 0.07f, 0.04f, 0.82f * alpha);
            GUI.DrawTexture(new Rect(x - 3f, y - 3f, width + 6f, height + 6f), Texture2D.whiteTexture);

            GUI.color = toastIsFirst
                ? new Color(1f, 0.78f, 0.22f, 0.96f * alpha)
                : new Color(0.45f, 0.62f, 0.32f, 0.92f * alpha);
            GUI.DrawTexture(new Rect(x, y, width, height), Texture2D.whiteTexture);

            GUI.color = toastIsFirst
                ? new Color(0.16f, 0.08f, 0.02f, alpha)
                : new Color(0.95f, 0.98f, 0.9f, alpha);
            GUI.Label(new Rect(x + 16f, y + 4f, width - 32f, height - 8f), toastText, toastIsFirst ? toastStyle : toastQuietStyle);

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
            GUI.Label(new Rect(0, Screen.height * 0.25f, Screen.width, 50), saved, title);
            GUI.color = old;
        }

        private static void Dim(float alpha)
        {
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, alpha);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;
        }

        private void MakeStyles()
        {
            title ??= new GUIStyle(GUI.skin.label) { fontSize = 34, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, wordWrap = true };
            quiet ??= new GUIStyle(GUI.skin.label) { fontSize = 15, wordWrap = true, normal = { textColor = new Color(0.85f, 0.85f, 0.85f) } };
            button ??= new GUIStyle(GUI.skin.button) { fontSize = 15, wordWrap = true };
            toastStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 22,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
            };
            toastQuietStyle ??= new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
            };
        }
    }
}
