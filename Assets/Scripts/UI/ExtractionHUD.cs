using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// Extraction at a glance, small in the bottom-right corner: the abdomen's Gene Sample slots ("Samples 1/2"), the
    /// extraction channel's bar while the player holds a zone it may use (or which bugs a zone is for when it may not),
    /// a red line when a hit breaks the channel, and the distance to the nearest usable zone while carrying samples.
    /// A short line also announces each sample picked up and each one dropped because the abdomen was full. Text is
    /// rebuilt only when it changes. Draws nothing outside a marsh with extraction zones or while gameplay is paused.
    /// </summary>
    public sealed class ExtractionHUD : MonoBehaviour
    {
        private const float NoticeSeconds = 2.8f;
        private const float InterruptSeconds = 1.6f;
        private static readonly Color SlotColor = new Color(0.55f, 1f, 0.6f);

        private MarshExtraction extraction;
        private AbdomenLoot hooked;
        private int shownCount = -1;
        private string countText = "";
        private int shownZone = -2;
        private bool shownAllowed;
        private int shownSeconds = -1;
        private int shownDistance = -1;
        private string zoneText = "";
        private string notice = "";
        private float noticeUntil = -100f;
        private bool noticeGood;
        private GUIStyle small;
        private GUIStyle body;
        private float stylesScale = -1f;

        public void Bind(MarshExtraction source) => extraction = source;

        private bool Showing => extraction != null && extraction.IsActive && extraction.HasPlayer && extraction.Abdomen != null
                                && !GameSession.GameplayPaused;

        private void OnDestroy() => Hook(null);

        private void Update()
        {
            if (extraction == null) return;
            Hook(extraction.Abdomen);
            if (hooked == null) return;

            if (hooked.Count != shownCount)
            {
                shownCount = hooked.Count;
                countText = $"SAMPLES {shownCount}/{AbdomenLoot.Capacity}";
            }
            RefreshZoneText();
        }

        private void Hook(AbdomenLoot abdomen)
        {
            if (hooked == abdomen) return;
            if (hooked != null)
            {
                hooked.Changed -= OnChanged;
                hooked.Overflowed -= OnOverflowed;
            }
            hooked = abdomen;
            shownCount = -1;
            if (hooked == null) return;
            hooked.Changed += OnChanged;
            hooked.Overflowed += OnOverflowed;
        }

        private void OnChanged()
        {
            if (hooked == null || hooked.Count <= shownCount || hooked.Count == 0) return;
            GeneSample latest = hooked.Samples[hooked.Count - 1];
            Notify($"Gene Sample: {latest.GeneName}  \u00b7  extract to bank it", true);
        }

        private void OnOverflowed(GeneSample sample) => Notify($"Abdomen full \u00b7 {sample.GeneName} dropped as a Gene Pod", false);

        private void Notify(string text, bool good)
        {
            notice = text;
            noticeGood = good;
            noticeUntil = Time.unscaledTime + NoticeSeconds;
        }

        private void RefreshZoneText()
        {
            int zone = extraction.ZoneIndex;
            ExtractionChannel channel = extraction.Channel;
            int seconds = zone >= 0 && extraction.ZoneAllowed ? Mathf.CeilToInt(channel.SecondsLeft * 10f) : -1;
            int distance = zone < 0 && hooked.Count > 0 && extraction.NearestUsable >= 0 ? Mathf.RoundToInt(extraction.NearestUsableDistance) : -1;
            if (zone == shownZone && extraction.ZoneAllowed == shownAllowed && seconds == shownSeconds && distance == shownDistance) return;
            shownZone = zone;
            shownAllowed = extraction.ZoneAllowed;
            shownSeconds = seconds;
            shownDistance = distance;

            if (zone >= 0)
            {
                ExtractionZoneKind kind = extraction.Sites[zone].Kind;
                string name = ExtractionZoneRules.Name(kind);
                zoneText = extraction.ZoneAllowed
                    ? $"Extracting \u00b7 {name}  {seconds / 10f:0.0}s"
                    : kind == ExtractionZoneKind.Canopy ? $"{name} \u00b7 flyers only" : $"{name} \u00b7 crawlers only";
            }
            else if (distance >= 0)
            {
                zoneText = $"{ExtractionZoneRules.Name(extraction.Sites[extraction.NearestUsable].Kind)}  {distance} m";
            }
            else
            {
                zoneText = "";
            }
        }

        private void OnGUI()
        {
            if (Event.current.type != EventType.Repaint || !Showing) return;
            UiTheme.Begin();
            EnsureStyles();

            float width = UiTheme.S(250f);
            float pad = UiTheme.S(10f);
            bool interrupted = Time.unscaledTime - extraction.LastInterruptTime < InterruptSeconds;
            bool hasZone = zoneText.Length > 0 || interrupted;
            bool channeling = extraction.ZoneIndex >= 0 && extraction.ZoneAllowed;
            float height = UiTheme.S(34f) + (hasZone ? UiTheme.S(22f) : 0f) + (channeling ? UiTheme.S(12f) : 0f);
            float x = Screen.width - width - UiTheme.S(20f);
            float y = Screen.height - height - UiTheme.S(20f);
            var panel = new Rect(x, y, width, height);
            UiTheme.Fill(panel, new Color(UiTheme.Panel.r, UiTheme.Panel.g, UiTheme.Panel.b, 0.62f), UiTheme.S(10f), UiTheme.Line);

            float line = y + pad * 0.6f;
            UiTheme.Label(new Rect(x + pad, line, width, UiTheme.S(22f)), countText, small, UiTheme.Muted);
            float slot = UiTheme.S(14f);
            for (int i = 0; i < AbdomenLoot.Capacity; i++)
            {
                var r = new Rect(x + width - pad - (AbdomenLoot.Capacity - i) * (slot + UiTheme.S(6f)), line + UiTheme.S(4f), slot, slot);
                bool filled = i < hooked.Count;
                Color fill = filled ? SlotColor : new Color(1f, 1f, 1f, 0.06f);
                UiTheme.Fill(r, fill, slot * 0.5f, filled ? (Color?)null : UiTheme.LineStrong);
            }
            line += UiTheme.S(26f);

            if (interrupted)
            {
                UiTheme.Label(new Rect(x + pad, line, width - pad * 2f, UiTheme.S(20f)), "Hit! Extraction interrupted", body, UiTheme.Danger);
                line += UiTheme.S(22f);
            }
            else if (zoneText.Length > 0)
            {
                Color tone = extraction.ZoneIndex >= 0 && !extraction.ZoneAllowed ? UiTheme.Faint : channeling ? SlotColor : UiTheme.Text;
                UiTheme.Label(new Rect(x + pad, line, width - pad * 2f, UiTheme.S(20f)), zoneText, body, tone);
                line += UiTheme.S(22f);
            }
            if (channeling)
            {
                var bar = new Rect(x + pad, line, width - pad * 2f, UiTheme.S(6f));
                UiTheme.Fill(bar, new Color(1f, 1f, 1f, 0.08f), UiTheme.S(3f));
                UiTheme.Fill(new Rect(bar.x, bar.y, bar.width * extraction.Channel.Progress, bar.height), SlotColor, UiTheme.S(3f));
            }

            if (Time.unscaledTime < noticeUntil)
            {
                float noticeWidth = UiTheme.S(420f);
                var rect = new Rect(Screen.width - noticeWidth - UiTheme.S(20f), y - UiTheme.S(28f), noticeWidth, UiTheme.S(22f));
                UiTheme.Label(rect, notice, UiTheme.SmallRight, noticeGood ? SlotColor : UiTheme.Accent);
            }
        }

        private void EnsureStyles()
        {
            if (small != null && Mathf.Approximately(stylesScale, UiTheme.Scale)) return;
            stylesScale = UiTheme.Scale;
            small = new GUIStyle(UiTheme.Small) { alignment = TextAnchor.MiddleLeft, wordWrap = false };
            body = new GUIStyle(UiTheme.Body) { alignment = TextAnchor.MiddleLeft, wordWrap = false };
        }
    }
}
