using DragonflyHunter.Core;
using DragonflyHunter.Nymph;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// Placeholder HUD drawn with IMGUI so it needs no Canvas setup.
    /// Shows EP, growth toward molting, dash readiness, hidden status, and the end screens.
    /// Replace with a proper UI Toolkit or Canvas HUD in Milestone 6.
    /// </summary>
    public class NymphHUD : MonoBehaviour
    {
        private NymphController nymph;
        private GUIStyle label;
        private GUIStyle big;

        private void Start()
        {
            nymph = FindFirstObjectByType<NymphController>();
        }

        private void Update()
        {
            RunState run = RunState.Instance;
            if (run == null) return;

            if ((run.IsDead || run.ReadyToMolt) && NymphInput.RestartPressed) run.Restart();
        }

        private void OnGUI()
        {
            RunState run = RunState.Instance;
            if (run == null) return;

            label ??= new GUIStyle(GUI.skin.label) { fontSize = 20 };
            big ??= new GUIStyle(GUI.skin.label) { fontSize = 40, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };

            GUI.Label(new Rect(20, 16, 400, 30), $"Evolution points: {run.EvolutionPoints}", label);
            DrawBar(new Rect(20, 50, 260, 18), run.GrowthNormalized, new Color(0.35f, 0.8f, 0.35f), "Growth");

            if (nymph != null)
            {
                DrawBar(new Rect(20, 76, 260, 10), nymph.DashReadiness, new Color(0.3f, 0.6f, 1f), null);
                if (nymph.IsHidden) GUI.Label(new Rect(20, 92, 300, 30), "Hidden in the reeds", label);
            }

            Rect centre = new Rect(0, Screen.height * 0.35f, Screen.width, 60);
            Rect sub = new Rect(0, Screen.height * 0.35f + 60, Screen.width, 40);
            GUIStyle subStyle = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };

            if (run.IsDead)
            {
                GUI.Label(centre, run.DeathCause ?? "You died", big);
                GUI.Label(sub, "Press R (or Start) to try again", subStyle);
            }
            else if (run.ReadyToMolt)
            {
                GUI.Label(centre, "Ready to molt!", big);
                GUI.Label(sub, "The adult stage comes in Milestone 2. Press R to play again.", subStyle);
            }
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
