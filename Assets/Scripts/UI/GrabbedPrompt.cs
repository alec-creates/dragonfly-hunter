using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// What a player sees while a mantis holds them: a small card below the aim point saying they are grabbed, the escape
    /// keys they can actually use right now (<see cref="MantisHudText.EscapePrompt"/>), and how close they are to breaking
    /// free. Reads the local player's <see cref="PlayerCombat"/>, which the host marks as held. Whether mashing can work
    /// comes from the holder's forelegs, whose parts every machine knows; until the holder is in view, and whenever the hold
    /// is too short, mashing and its bar are left out. Created at start-up and kept across scene loads, so every species
    /// and scene gets it without wiring.
    /// </summary>
    public class GrabbedPrompt : MonoBehaviour
    {
        private PlayerCombat player;
        private bool holderKnown;
        private bool canMash;
        private float nextSearch;
        private GUIStyle titleStyle;
        private GUIStyle lineStyle;
        private string prompt = "";
        private float promptWidth;
        private int promptSize;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("GrabbedPrompt");
            go.AddComponent<GrabbedPrompt>();
            DontDestroyOnLoad(go);
        }

        private void Update()
        {
            if (player != null && player.IsSpawned && player.IsOwner)
            {
                ReadHold();
                return;
            }
            player = null;
            if (Time.unscaledTime < nextSearch) return;
            nextSearch = Time.unscaledTime + 0.5f;
            PlayerCombat[] found = FindObjectsByType<PlayerCombat>(FindObjectsInactive.Exclude);
            for (int i = 0; i < found.Length; i++)
                if (found[i].IsSpawned && found[i].IsOwner) player = found[i];
        }

        // Once per hold: the forelegs, and so the length of the hold, do not change during it.
        private void ReadHold()
        {
            if (!player.IsHeld)
            {
                holderKnown = canMash = false;
                return;
            }
            if (holderKnown) return;
            MantisGrabber holder = player.Holder;
            if (holder == null || !holder.TryGetComponent(out IMarshBug mantis) || mantis.Build == null) return;
            holderKnown = true;
            canMash = MantisSettings.Load().Tuning.Grab.CanMashOut(mantis.Build.AbilitySeconds(PartAbility.Grab));
        }

        private void OnGUI()
        {
            if (player == null || !player.IsHeld || Event.current.type != EventType.Repaint) return;
            if (GameSession.GameplayPaused || (RunState.Instance != null && RunState.Instance.IsDead)) return;
            UiTheme.Begin();

            titleStyle ??= new GUIStyle(UiTheme.Eyebrow) { alignment = TextAnchor.UpperCenter };
            lineStyle ??= new GUIStyle(UiTheme.Small) { alignment = TextAnchor.UpperCenter };
            // The theme rebuilds its styles when the screen size changes; keep the copies' sizes in step.
            titleStyle.fontSize = lineStyle.fontSize = UiTheme.TextSize(14f);
            MeasurePrompt(MantisHudText.EscapePrompt(canMash, player.CanDashFree, player.CanDustFree));

            float pad = UiTheme.S(16f);
            // With all three ways out the line is longer than the usual card.
            float width = Mathf.Max(UiTheme.S(460f), promptWidth + pad * 2f);
            float height = UiTheme.S(92f);
            var card = new Rect((Screen.width - width) * 0.5f, Screen.height * 0.5f + UiTheme.S(70f), width, height);
            UiTheme.Fill(card, UiTheme.Panel, UiTheme.S(10f), UiTheme.Danger);

            UiTheme.Label(new Rect(card.x, card.y + UiTheme.S(10f), width, UiTheme.S(20f)), "GRABBED BY A MANTIS", titleStyle, UiTheme.Danger);
            UiTheme.Label(new Rect(card.x, card.y + UiTheme.S(34f), width, UiTheme.S(20f)),
                prompt, lineStyle, UiTheme.Text);

            if (!canMash) return;
            var bar = new Rect(card.x + pad, card.yMax - pad - UiTheme.S(6f), width - pad * 2f, UiTheme.S(6f));
            UiTheme.Fill(bar, new Color(0f, 0f, 0f, 0.45f), bar.height * 0.5f);
            float escape = player.EscapeProgress;
            if (escape > 0f)
                UiTheme.Fill(new Rect(bar.x, bar.y, bar.width * escape, bar.height), UiTheme.Accent, bar.height * 0.5f);
        }

        // Measuring allocates, so only when the words or their size change.
        private void MeasurePrompt(string text)
        {
            if (text == prompt && lineStyle.fontSize == promptSize) return;
            prompt = text;
            promptSize = lineStyle.fontSize;
            promptWidth = UiTheme.Width(lineStyle, text);
        }
    }
}
