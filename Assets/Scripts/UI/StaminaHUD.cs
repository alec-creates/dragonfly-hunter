using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// The flown dragonfly's stamina where the eyes already are, just under the dash pips: a thin bar notched at the price
    /// of each strike, bright while it is filling, with a word when it matters (one strike left, tired, resting, rested)
    /// and after a strike that caught nothing. Hidden in flight while the bar is full. What to say is decided by
    /// <see cref="StaminaReadout"/>. Created at start-up and kept across scene loads, like the other prompts.
    /// </summary>
    public class StaminaHUD : MonoBehaviour
    {
        private const float SearchSeconds = 0.5f;
        private const float BarWidth = 120f;
        private const float BarHeight = 5f;
        private const float BarTop = 62f;
        private const float LineTop = 70f;
        private const float LineHeight = 24f;

        private static readonly Color Back = new Color(0f, 0f, 0f, 0.45f);
        private static readonly Color Notch = new Color(0f, 0f, 0f, 0.75f);
        private static readonly Color Fresh = new Color(0.35f, 0.82f, 0.86f, 0.95f);
        private static readonly Color Resting = new Color(0.55f, 0.88f, 0.5f, 1f);

        private DragonflyController dragonfly;
        private DragonflyStamina stamina;
        private CompoundEyeFocus focus;
        private DragonflyCatcher catcher;
        private PlayerCombat combat;
        private float nextSearch;
        private GUIStyle line;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("StaminaHUD");
            go.AddComponent<StaminaHUD>();
            DontDestroyOnLoad(go);
        }

        private void Update()
        {
            if (dragonfly != null && dragonfly.IsFlownHere) return;
            dragonfly = null;
            if (Time.unscaledTime < nextSearch) return;
            nextSearch = Time.unscaledTime + SearchSeconds;
            DragonflyController[] found = FindObjectsByType<DragonflyController>(FindObjectsInactive.Exclude);
            for (int i = 0; i < found.Length; i++)
                if (found[i].IsFlownHere) dragonfly = found[i];
            if (dragonfly == null) return;
            stamina = DragonflyStamina.Ensure(dragonfly.gameObject);
            focus = CompoundEyeFocus.Ensure(dragonfly.gameObject);
            catcher = dragonfly.GetComponent<DragonflyCatcher>();
            combat = dragonfly.GetComponent<PlayerCombat>();
        }

        private void OnGUI()
        {
            if (dragonfly == null || Event.current.type != EventType.Repaint || GameSession.GameplayPaused) return;
            if (RunState.Instance != null && RunState.Instance.IsDead) return;
            // The advice is about hunting in the marsh; an Arena fight has its own HUD.
            if (GameSession.Exists && GameSession.Instance.InArena) return;

            bool refused = focus.JustRefused;
            bool missed = catcher != null && catcher.JustWhiffed;
            StaminaMood mood = stamina.Mood;
            if (mood == StaminaMood.Fresh && stamina.Level >= 1f && !focus.IsFocused && !missed) return;

            UiTheme.Begin();
            float middle = Screen.height * 0.5f;
            DrawBar(middle + UiTheme.S(BarTop), refused ? UiTheme.Danger : ColorOf(mood));

            // FlightHUD writes its own line here after a refusal, and GrabbedPrompt's card covers it during a hold.
            if (refused || (combat != null && combat.IsHeld)) return;
            string text = missed ? "Missed" : StaminaReadout.Line(mood);
            if (text.Length == 0) return;
            line ??= new GUIStyle(UiTheme.Small) { alignment = TextAnchor.UpperCenter };
            line.fontSize = UiTheme.TextSize(15f);
            // Over the body and the marsh behind it, so it needs an edge of its own.
            UiTheme.OutlinedLabel(new Rect(0f, middle + UiTheme.S(LineTop), Screen.width, UiTheme.S(LineHeight)), text, line,
                          missed ? UiTheme.Text : ColorOf(mood));
        }

        private void DrawBar(float y, Color color)
        {
            float width = UiTheme.S(BarWidth);
            float height = UiTheme.S(BarHeight);
            float x = (Screen.width - width) * 0.5f;
            UiTheme.Fill(new Rect(x, y, width, height), Back, height * 0.5f);
            // Dimmer until the breath comes back: a bar that is not filling yet should not look as if it is.
            if (stamina.Level < 1f && !stamina.IsRecovering) color.a *= 0.65f;
            UiTheme.Fill(new Rect(x, y, width * stamina.Level, height), color, height * 0.5f);

            float cost = stamina.InterceptCost;
            float notch = Mathf.Max(1f, UiTheme.S(2f));
            for (float at = cost; cost > 0f && at < 1f; at += cost)
                UiTheme.Fill(new Rect(x + width * at - notch * 0.5f, y, notch, height), Notch);
        }

        private static Color ColorOf(StaminaMood mood)
        {
            switch (mood)
            {
                case StaminaMood.LastStrike: return UiTheme.Accent;
                case StaminaMood.Spent: return UiTheme.Danger;
                case StaminaMood.Resting:
                case StaminaMood.Rested: return Resting;
                default: return Fresh;
            }
        }
    }
}
