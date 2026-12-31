using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// The apex territory as one small badge at the top of the screen (the marsh panel owns the right corner), for a local
    /// Apex Elder only: where the marsh's centre is, the claim filling up, then "CROWNED" with the defense time, or the
    /// seconds left to get back when the wearer strays. Finishing a defense adds a short line naming the morph it unlocked,
    /// or saying the bloodline grew when none was left. Text is rebuilt only when a number changes. Draws nothing for
    /// anyone else or while paused.
    /// </summary>
    public sealed class TerritoryHUD : MonoBehaviour
    {
        private const float NoticeSeconds = 6f;
        private const float Width = 270f;
        private const float Height = 54f;
        /// <summary>
        /// Gap from the middle of the screen to the badge's right edge. The middle belongs to the dive warning and to a
        /// timed run's clock: beside them it never covers either.
        /// </summary>
        private const float FromMiddle = 200f;

        private MarshTerritory territory;
        private int shownSeconds = -1;
        private string defense = "";
        private int shownDistance = -1;
        private string distance = "";
        private int shownAway = -1;
        private string away = "";
        private float noticeFor = -1f;
        private string notice = "";
        private GUIStyle titleStyle;
        private GUIStyle lineStyle;
        private GUIStyle noticeStyle;

        public void Bind(MarshTerritory source) => territory = source;

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || territory == null || GameSession.GameplayPaused) return;
            ApexTerritory hold = territory.Hold;
            if (hold == null) return;
            UiTheme.Begin();
            titleStyle ??= new GUIStyle(UiTheme.Eyebrow);
            lineStyle ??= new GUIStyle(UiTheme.Small);
            noticeStyle ??= new GUIStyle(UiTheme.Small) { alignment = TextAnchor.UpperRight };
            titleStyle.fontSize = lineStyle.fontSize = noticeStyle.fontSize = UiTheme.TextSize(14f);

            var panel = new Rect(Screen.width * 0.5f - UiTheme.S(FromMiddle + Width), UiTheme.S(8f), UiTheme.S(Width), UiTheme.S(Height));
            Color back = UiTheme.Panel;
            back.a = 0.62f;
            UiTheme.Fill(panel, back, UiTheme.S(10f), hold.IsCrowned ? UiTheme.Accent : UiTheme.Line);
            float pad = UiTheme.S(14f);
            var title = new Rect(panel.x + pad, panel.y + UiTheme.S(5f), panel.width - pad * 2f, UiTheme.S(20f));
            var line = new Rect(title.x, panel.y + UiTheme.S(24f), title.width, UiTheme.S(20f));
            var bar = new Rect(title.x, panel.yMax - UiTheme.S(8f), title.width, Mathf.Max(2f, UiTheme.S(3f)));

            if (hold.IsCrowned)
            {
                UiTheme.Label(title, "CROWNED", titleStyle, UiTheme.Accent);
                if (hold.IsAway) UiTheme.Label(line, AwayText(hold), lineStyle, UiTheme.Danger);
                else UiTheme.Label(line, hold.IsDefended ? "Marsh defended" : DefenseText(hold), lineStyle, UiTheme.Text);
                Bar(bar, hold.DefenseSeconds / ApexTerritory.DefenseGoalSeconds);
            }
            else
            {
                UiTheme.Label(title, "APEX TERRITORY", titleStyle, UiTheme.Muted);
                string text = territory.RivalCrowned ? "A rival wears the crown"
                    : hold.IsDefended ? "Defended in this life"
                    : hold.Claim > 0f ? "Claiming, stay inside" : DistanceText();
                UiTheme.Label(line, text, lineStyle, UiTheme.Text);
                Bar(bar, hold.Claim);
            }

            if (Time.unscaledTime - territory.DefendedTime < NoticeSeconds)
            {
                // A long morph name runs left, away from the dive warning at this height.
                var below = new Rect(title.x, panel.yMax + UiTheme.S(6f), title.width, UiTheme.S(20f));
                UiTheme.Label(below, NoticeText(), noticeStyle, UiTheme.Accent);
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

        private string AwayText(ApexTerritory hold)
        {
            int seconds = Mathf.CeilToInt(hold.AwayLeft);
            if (seconds != shownAway)
            {
                shownAway = seconds;
                away = $"Return to the center, {seconds}s";
            }
            return away;
        }

        private string NoticeText()
        {
            if (noticeFor != territory.DefendedTime)
            {
                noticeFor = territory.DefendedTime;
                notice = territory.DefendedMorph != null ? "Morph unlocked: " + territory.DefendedMorph.Name : "Your bloodline grows";
            }
            return notice;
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
