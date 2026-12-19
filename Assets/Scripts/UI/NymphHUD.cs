using DragonflyHunter.Core;
using DragonflyHunter.Nymph;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// Placeholder HUD for the nymph phase, drawn with IMGUI so it needs no Canvas setup.
    /// Shows generation, EP, growth toward molting, dash readiness and hidden status, and
    /// triggers the molt when the grown nymph is in the reeds and the player presses Interact.
    /// Death and generation screens are drawn by <see cref="GameSession"/>.
    /// </summary>
    public class NymphHUD : MonoBehaviour
    {
        private NymphController nymph;
        private GUIStyle label;
        private GUIStyle big;
        private GUIStyle sub;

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

            label ??= new GUIStyle(GUI.skin.label) { fontSize = 20 };
            big ??= new GUIStyle(GUI.skin.label) { fontSize = 36, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            sub ??= new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter };

            int generation = GameSession.Exists ? GameSession.Instance.Generation : 1;
            GUI.Label(new Rect(20, 16, 400, 30), $"Generation {generation}", label);
            GUI.Label(new Rect(20, 44, 400, 30), $"Evolution points: {run.EvolutionPoints}", label);
            DrawBar(new Rect(20, 78, 260, 18), run.GrowthNormalized, new Color(0.35f, 0.8f, 0.35f), run.MoltLabel);
            DrawInstarMark();
            DrawInstarPerk();

            if (nymph != null)
            {
                DrawBar(new Rect(20, 104, 260, 10), nymph.DashReadiness, new Color(0.3f, 0.6f, 1f), null);
                if (nymph.IsHidden) GUI.Label(new Rect(20, 120, 300, 30), "Hidden in the reeds", label);
            }

            FlightHUD.DrawQuickTestBadge(label);

            if (run.FeedbackFresh(ThreatBeat.ReedAmbush, 1.1f))
            {
                GUI.Label(new Rect(0, Screen.height * 0.2f, Screen.width, 40),
                    $"Reed ambush  +{EvolutionCatalog.ReedAmbushBonusEp} EP", big);
            }

            if (run.ReadyToMolt && !run.IsDead && !GameSession.GameplayPaused)
            {
                Rect top = new Rect(0, Screen.height * 0.12f, Screen.width, 50);
                Rect line = new Rect(0, Screen.height * 0.12f + 48, Screen.width, 32);
                GUI.Label(top, "Ready to molt!", big);
                GUI.Label(line, nymph != null && nymph.IsHidden
                    ? "Press E (or Y) to climb the reeds and molt"
                    : "Swim into a reed bed to climb out and molt", sub);
            }
        }

        private static void DrawInstarMark()
        {
            Color old = GUI.color;
            GUI.color = Color.white;
            GUI.DrawTexture(new Rect(20f + 260f * 0.5f - 1f, 76f, 2f, 22f), Texture2D.whiteTexture);
            GUI.color = old;
        }

        private void DrawInstarPerk()
        {
            if (!GameSession.Exists) return;
            MidRunPerks.Definition perk = MidRunPerks.Get(GameSession.Instance.Lineage.InstarPerkId);
            if (perk == null) return;
            GUI.Label(new Rect(20, 152, 460, 28), $"Instar: {perk.Name} (this generation)", label);
        }

        private static void DrawBar(Rect rect, float fill, Color color, string caption)
        {
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.5f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(fill), rect.height), Texture2D.whiteTexture);
            GUI.color = old;
            if (!string.IsNullOrEmpty(caption)) GUI.Label(new Rect(rect.xMax + 8, rect.y - 4, 120, 26), caption);
        }
    }
}
