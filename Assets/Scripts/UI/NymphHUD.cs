using DragonflyHunter.Core;
using DragonflyHunter.Nymph;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// Placeholder HUD for the nymph phase, drawn with IMGUI so it needs no Canvas setup.
    /// Shows generation, growth toward molting, dash readiness and hidden status, and
    /// triggers the molt when the grown nymph is in the reeds and the player presses Interact.
    /// Death and generation screens are drawn by <see cref="GameSession"/>.
    /// </summary>
    public class NymphHUD : MonoBehaviour
    {
        private NymphController nymph;

        private void Start()
        {
            nymph = NymphController.FindInScene();
        }

        private void Update()
        {
            if (GameSession.GameplayPaused || nymph == null) return;
            RunState run = RunState.Instance;
            if (run == null || !run.ReadyToMolt || !nymph.IsHidden) return;

            // Real nymphs climb a reed stem out of the water to molt.
            if (CommonInput.InteractPressed && !PauseMenu.IsOpen) GameSession.Instance.Molt();
        }

        private void OnGUI()
        {
            UiTheme.Begin();
            RunState run = RunState.Instance;
            if (run == null) return;

            int generation = GameSession.Exists ? GameSession.Instance.Generation : 1;
            GUI.Label(Scaled(20, 16, 400, 30), $"Generation {generation}", UiTheme.HudLabel);
            DrawBar(Scaled(20, 50, 260, 18), run.GrowthNormalized, new Color(0.35f, 0.8f, 0.35f), run.MoltLabel);

            if (nymph != null)
            {
                DrawBar(Scaled(20, 76, 260, 10), nymph.DashReadiness, new Color(0.3f, 0.6f, 1f), null);
                if (nymph.IsHidden) GUI.Label(Scaled(20, 92, 300, 30), "Hidden in the reeds", UiTheme.HudLabel);
            }

            FlightHUD.DrawQuickTestBadge();

            if (run.FeedbackFresh(ThreatBeat.ReedAmbush, 1.1f))
                GUI.Label(new Rect(0, Screen.height * 0.33f, Screen.width, UiTheme.S(40f)), "Reed ambush!", UiTheme.HudBig);

            if (run.ReadyToMolt && !run.IsDead && !GameSession.GameplayPaused)
            {
                Rect top = new Rect(0, Screen.height * 0.12f, Screen.width, UiTheme.S(50f));
                Rect line = new Rect(0, Screen.height * 0.12f + UiTheme.S(48f), Screen.width, UiTheme.S(32f));
                GUI.Label(top, "Ready to molt!", UiTheme.HudBig);
                GUI.Label(line, nymph != null && nymph.IsHidden
                    ? "Press E (or Y) to climb the reeds and molt"
                    : "Swim into a reed bed to climb out and molt", UiTheme.HudSub);
            }
        }

        /// <summary>A rectangle in reference pixels from the top left corner.</summary>
        private static Rect Scaled(float x, float y, float width, float height) =>
            new Rect(UiTheme.S(x), UiTheme.S(y), UiTheme.S(width), UiTheme.S(height));

        private static void DrawBar(Rect rect, float fill, Color color, string caption)
        {
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.5f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(fill), rect.height), Texture2D.whiteTexture);
            GUI.color = old;
            if (!string.IsNullOrEmpty(caption)) GUI.Label(new Rect(rect.xMax + UiTheme.S(8f), rect.y - UiTheme.S(4f), UiTheme.S(120f), UiTheme.S(26f)), caption, UiTheme.HudCaption);
        }
    }
}
