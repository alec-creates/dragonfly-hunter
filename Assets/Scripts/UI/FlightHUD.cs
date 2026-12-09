using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// Placeholder HUD for the flight test: crosshair, EP, catch count, dart meter,
    /// and a "+EP" pop-up on each catch. IMGUI so it needs no Canvas setup.
    /// </summary>
    public class FlightHUD : MonoBehaviour
    {
        private DragonflyController dragonfly;
        private DragonflyCatcher catcher;
        private InterceptAssist assist;
        private GUIStyle label;
        private GUIStyle centre;
        private GUIStyle popup;
        private string popupText;
        private float popupTime;

        private void Start()
        {
            dragonfly = FindFirstObjectByType<DragonflyController>();
            if (dragonfly != null)
            {
                catcher = dragonfly.GetComponent<DragonflyCatcher>();
                assist = dragonfly.GetComponent<InterceptAssist>();
            }
            if (catcher != null) catcher.CaughtFly += OnCaught;
        }

        private void OnDestroy()
        {
            if (catcher != null) catcher.CaughtFly -= OnCaught;
        }

        private void OnCaught(int ep)
        {
            popupText = $"+{ep} EP";
            popupTime = Time.unscaledTime;
        }

        private void Update()
        {
            if (FlightInput.RestartPressed && RunState.Instance != null) RunState.Instance.Restart();
        }

        private void OnGUI()
        {
            label ??= new GUIStyle(GUI.skin.label) { fontSize = 20 };
            centre ??= new GUIStyle(GUI.skin.label) { fontSize = 28, alignment = TextAnchor.MiddleCenter };
            popup ??= new GUIStyle(GUI.skin.label) { fontSize = 32, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };

            // Crosshair: turns gold when a target is locked.
            Color old = GUI.color;
            GUI.color = assist != null && assist.CurrentTarget != null ? new Color(1f, 0.85f, 0.2f) : Color.white;
            GUI.Label(new Rect(Screen.width / 2f - 20, Screen.height / 2f - 20, 40, 40), "+", centre);
            GUI.color = old;

            if (RunState.Instance != null)
                GUI.Label(new Rect(20, 16, 400, 30), $"Evolution points: {RunState.Instance.EvolutionPoints}", label);
            if (catcher != null)
                GUI.Label(new Rect(20, 44, 400, 30), $"Flies caught: {catcher.CatchCount}", label);
            if (dragonfly != null)
                DrawBar(new Rect(20, 80, 200, 10), dragonfly.DartReadiness, new Color(0.3f, 0.6f, 1f));

            float since = Time.unscaledTime - popupTime;
            if (!string.IsNullOrEmpty(popupText) && since < 0.8f)
            {
                GUI.color = new Color(1f, 0.9f, 0.3f, 1f - since / 0.8f);
                GUI.Label(new Rect(0, Screen.height / 2f - 80 - since * 40f, Screen.width, 40), popupText, popup);
                GUI.color = old;
            }

            if (Cursor.lockState != CursorLockMode.Locked)
                GUI.Label(new Rect(0, Screen.height - 60, Screen.width, 40), "Click to capture the mouse", centre);
        }

        private static void DrawBar(Rect rect, float fill, Color color)
        {
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.5f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(fill), rect.height), Texture2D.whiteTexture);
            GUI.color = old;
        }
    }
}
