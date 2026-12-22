using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// The apex territory as one small badge in the top-right corner, for a local Apex Elder only: where the marsh's centre
    /// is, the claim filling up, then "CROWNED" with the defense time. Finishing a defense adds a short line naming the
    /// morph it unlocked. Text is rebuilt only when a number changes. Draws nothing for anyone else or while paused.
    /// </summary>
    public sealed class TerritoryHUD : MonoBehaviour
    {
        private const float NoticeSeconds = 6f;
        private const float Width = 220f;

        private MarshTerritory territory;
        private int shownSeconds = -1;
        private string defense = "";
        private int shownDistance = -1;
        private string distance = "";

        public void Bind(MarshTerritory source) => territory = source;

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || territory == null || GameSession.GameplayPaused) return;
            ApexTerritory hold = territory.Hold;
            if (hold == null) return;
            UiTheme.Begin();

            var panel = new Rect(Screen.width - UiTheme.S(Width + 20f), UiTheme.S(48f), UiTheme.S(Width), UiTheme.S(62f));
            Color back = UiTheme.Panel;
            back.a = 0.62f;
            UiTheme.Fill(panel, back, UiTheme.S(10f), hold.IsCrowned ? UiTheme.Accent : UiTheme.Line);
            float pad = UiTheme.S(14f);
            var title = new Rect(panel.x + pad, panel.y + UiTheme.S(8f), panel.width - pad * 2f, UiTheme.S(20f));
            var line = new Rect(title.x, panel.y + UiTheme.S(29f), title.width, UiTheme.S(20f));
            var bar = new Rect(title.x, panel.yMax - UiTheme.S(9f), title.width, Mathf.Max(2f, UiTheme.S(3f)));

            if (hold.IsCrowned)
            {
                UiTheme.Label(title, "CROWNED", UiTheme.Eyebrow, UiTheme.Accent);
                UiTheme.Label(line, hold.IsDefended ? "Marsh defended" : DefenseText(hold), UiTheme.Small, UiTheme.Text);
                Bar(bar, hold.DefenseSeconds / ApexTerritory.DefenseGoalSeconds);
            }
            else
            {
                UiTheme.Label(title, "APEX TERRITORY", UiTheme.Eyebrow, UiTheme.Muted);
                string text = territory.RivalCrowned ? "A rival wears the crown"
                    : hold.Claim > 0f ? "Claiming, stay inside" : DistanceText();
                UiTheme.Label(line, text, UiTheme.Small, UiTheme.Text);
                Bar(bar, hold.Claim);
            }

            if (Time.unscaledTime - territory.DefendedTime < NoticeSeconds && territory.DefendedMorph != null)
            {
                var notice = new Rect(title.x, panel.yMax + UiTheme.S(6f), title.width, UiTheme.S(20f));
                UiTheme.Label(notice, "Morph unlocked: " + territory.DefendedMorph.Name, UiTheme.Small, UiTheme.Accent);
            }
        }

        private static void Bar(Rect rect, float share)
        {
            UiTheme.Fill(rect, UiTheme.LineStrong, rect.height * 0.5f);
            share = Mathf.Clamp01(share);
            if (share > 0f) UiTheme.Fill(new Rect(rect.x, rect.y, rect.width * share, rect.height), UiTheme.Accent, rect.height * 0.5f);
        }

        private string DefenseText(ApexTerritory hold)
        {
            int seconds = Mathf.FloorToInt(hold.DefenseSeconds);
            if (seconds != shownSeconds)
            {
                shownSeconds = seconds;
                defense = $"Defended {seconds}s of {ApexTerritory.DefenseGoalSeconds:0}s";
            }
            return defense;
        }

        private string DistanceText()
        {
            int metres = Mathf.RoundToInt(territory.Distance);
            if (metres != shownDistance)
            {
                shownDistance = metres;
                distance = $"Claim the marsh center, {metres} m";
            }
            return distance;
        }
    }
}
