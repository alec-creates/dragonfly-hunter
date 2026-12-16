using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// What a player sees while a mantis holds them: a small card below the aim point saying they are grabbed, the escape
    /// keys they can actually use right now (<see cref="MantisHudText.EscapePrompt"/>), and how close they are to breaking
    /// free. Reads the local player's <see cref="PlayerCombat"/>, which the host marks as held. Created at start-up and
    /// kept across scene loads, so every species and scene gets it without wiring.
    /// </summary>
    public class GrabbedPrompt : MonoBehaviour
    {
        private PlayerCombat player;
        private float nextSearch;
        private GUIStyle titleStyle;
        private GUIStyle lineStyle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("GrabbedPrompt");
            go.AddComponent<GrabbedPrompt>();
            DontDestroyOnLoad(go);
        }

        private void Update()
        {
            if (player != null && player.IsSpawned && player.IsOwner) return;
            player = null;
            if (Time.unscaledTime < nextSearch) return;
            nextSearch = Time.unscaledTime + 0.5f;
            PlayerCombat[] found = FindObjectsByType<PlayerCombat>(FindObjectsInactive.Exclude);
            for (int i = 0; i < found.Length; i++)
                if (found[i].IsSpawned && found[i].IsOwner) player = found[i];
        }

        private void OnGUI()
        {
            if (player == null || !player.IsHeld || Event.current.type != EventType.Repaint) return;
            if (GameSession.GameplayPaused || (RunState.Instance != null && RunState.Instance.IsDead)) return;
            UiTheme.Begin();

            float width = UiTheme.S(460f);
            float height = UiTheme.S(92f);
            var card = new Rect((Screen.width - width) * 0.5f, Screen.height * 0.5f + UiTheme.S(70f), width, height);
            UiTheme.Fill(card, UiTheme.Panel, UiTheme.S(10f), UiTheme.Danger);

            float pad = UiTheme.S(16f);
            titleStyle ??= new GUIStyle(UiTheme.Eyebrow) { alignment = TextAnchor.UpperCenter };
            lineStyle ??= new GUIStyle(UiTheme.Small) { alignment = TextAnchor.UpperCenter };
            // The theme rebuilds its styles when the screen size changes; keep the copies' sizes in step.
            titleStyle.fontSize = UiTheme.Eyebrow.fontSize;
            lineStyle.fontSize = UiTheme.Small.fontSize;
            UiTheme.Label(new Rect(card.x, card.y + UiTheme.S(10f), width, UiTheme.S(20f)), "GRABBED BY A MANTIS", titleStyle, UiTheme.Danger);
            UiTheme.Label(new Rect(card.x, card.y + UiTheme.S(34f), width, UiTheme.S(20f)),
                MantisHudText.EscapePrompt(player.CanDashFree, player.CanDustFree), lineStyle, UiTheme.Text);

            var bar = new Rect(card.x + pad, card.yMax - pad - UiTheme.S(6f), width - pad * 2f, UiTheme.S(6f));
            UiTheme.Fill(bar, new Color(0f, 0f, 0f, 0.45f), bar.height * 0.5f);
            float escape = player.EscapeProgress;
            if (escape > 0f)
                UiTheme.Fill(new Rect(bar.x, bar.y, bar.width * escape, bar.height), UiTheme.Accent, bar.height * 0.5f);
        }
    }
}
