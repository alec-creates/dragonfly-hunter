using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// Small, clean health bars over the NPC bugs the local player has bitten (<see cref="NpcHitMarks"/>): a thin
    /// dark track, the remaining vitality in the danger red, and a pale chunk showing the last bite that drains away.
    /// Anchored above the bug in the world and following it; it fades out a few seconds after the last hit or as the
    /// bug leaves range (<see cref="HitBarRules"/>). Created once at start-up and kept across scenes; draws nothing
    /// until a bite lands.
    /// </summary>
    public sealed class NpcHealthBars : MonoBehaviour
    {
        private const float HeadHeight = 0.75f;
        private const float BarWidth = 58f;
        private const float BarHeight = 5f;

        private static readonly Color Track = new Color(UiTheme.Ink.r, UiTheme.Ink.g, UiTheme.Ink.b, 0.72f);
        private static readonly Color ChipColor = new Color(UiTheme.Text.r, UiTheme.Text.g, UiTheme.Text.b, 0.75f);

        private Camera view;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            NpcHitMarks.Clear();
            var go = new GameObject("NpcHealthBars");
            DontDestroyOnLoad(go);
            go.AddComponent<NpcHealthBars>();
        }

        private void Update() => NpcHitMarks.Tick(Time.deltaTime);

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint) return;
            var marks = NpcHitMarks.All;
            if (marks.Count == 0) return;
            RunState run = RunState.Instance;
            if (run != null && run.IsDead) return;
            if (view == null || !view.isActiveAndEnabled) view = Camera.main;
            if (view == null) return;

            Color old = GUI.color;
            for (int i = 0; i < marks.Count; i++)
            {
                NpcHitMarks.Mark mark = marks[i];
                Vector3 head = mark.LastPosition + Vector3.up * HeadHeight;
                Vector3 screen = view.WorldToScreenPoint(head);
                if (screen.z <= 0.2f) continue;
                float alpha = HitBarRules.TimeAlpha(mark.SinceHit, mark.Eaten) * HitBarRules.RangeAlpha(screen.z);
                if (alpha <= 0.01f) continue;

                // A touch smaller with distance, so a far bar does not cover the bug, never below 70 %.
                float size = Mathf.Clamp(10f / Mathf.Max(1f, screen.z), 0.7f, 1f);
                float width = Mathf.Round(UiTheme.S(BarWidth) * size);
                float height = Mathf.Max(3f, Mathf.Round(UiTheme.S(BarHeight) * size));
                float x = Mathf.Round(screen.x - width / 2f);
                float y = Mathf.Round(Screen.height - screen.y - height / 2f);
                float edge = Mathf.Max(1f, Mathf.Round(UiTheme.S(1f)));

                Draw(new Rect(x - edge, y - edge, width + edge * 2f, height + edge * 2f), Track, alpha);
                float fill = mark.Fill;
                if (mark.Chip > fill) Draw(new Rect(x + width * fill, y, width * (mark.Chip - fill), height), ChipColor, alpha);
                if (fill > 0f) Draw(new Rect(x, y, width * fill, height), UiTheme.Danger, alpha);
            }
            GUI.color = old;
        }

        private static void Draw(Rect rect, Color color, float alpha)
        {
            color.a *= alpha;
            GUI.color = color;
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
        }
    }
}
