using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.Nymph;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// IMGUI HUD for a moth life, both stages. As a larva: growth from leaves, scurry readiness, and the pupate
    /// prompt (Interact molts in place once grown). As an adult: nectar toward the clutch, the four milestones
    /// from <see cref="MothLifeTracker"/>, flutter readiness, and the host-plant prompt. The live marsh switches it
    /// on only while the lineage is a moth.
    /// </summary>
    public class MothHUD : MonoBehaviour
    {
        [SerializeField] private LiveMarsh liveMarsh;
        [SerializeField] private MothLife life;
        [SerializeField] private MothLarvaController larva;
        [SerializeField] private HostPlant hostPlant;

        private bool IsLarva => liveMarsh != null && !liveMarsh.IsAdult;

        private void Update()
        {
            if (!IsLarva || GameSession.GameplayPaused) return;
            RunState run = RunState.Instance;
            if (run == null || run.IsDead || !run.ReadyToMolt) return;
            // A grown caterpillar spins its cocoon where it stands.
            if (CommonInput.InteractPressed && !PauseMenu.IsOpen) GameSession.Instance.Molt();
        }

        private void OnGUI()
        {
            UiTheme.Begin();
            RunState run = RunState.Instance;
            if (run == null || life == null) return;

            int generation = GameSession.Exists ? GameSession.Instance.Generation : 1;
            GUI.Label(Scaled(20, 16, 400, 30), $"Moth  ·  Generation {generation}", UiTheme.HudLabel);

            MothLifeTracker tracker = life.Tracker;
            if (IsLarva) DrawLarva(run);
            else DrawAdult(tracker);

            float y = 122f;
            DrawMilestone(ref y, "Larva fed", tracker.HasFedLarva);
            DrawMilestone(ref y, "Rare bloom", tracker.HasRareBloom);
            DrawMilestone(ref y, "Evaded a predator", tracker.HasEvadedPredator);
            DrawMilestone(ref y, "Host plant", tracker.HasHostPlant);

            FlightHUD.DrawQuickTestBadge();

            if (!string.IsNullOrEmpty(life.LastNews) && Time.unscaledTime - life.LastNewsTime < 2.5f)
                GUI.Label(new Rect(0, Screen.height * 0.33f, Screen.width, UiTheme.S(34f)), life.LastNews, UiTheme.HudSub);
        }

        private void DrawLarva(RunState run)
        {
            DrawBar(Scaled(20, 50, 260, 18), run.GrowthNormalized, new Color(0.45f, 0.8f, 0.3f), run.MoltLabel);
            if (larva != null) DrawBar(Scaled(20, 76, 260, 10), larva.ScurryReadiness, new Color(0.3f, 0.6f, 1f), null);
            GUI.Label(Scaled(20, 90, 420, 30), "Crawl over leaves to eat", UiTheme.HudLabel);

            if (run.ReadyToMolt && !run.IsDead && !GameSession.GameplayPaused)
            {
                GUI.Label(new Rect(0, Screen.height * 0.12f, Screen.width, UiTheme.S(50f)), "Ready to pupate!", UiTheme.HudBig);
                GUI.Label(new Rect(0, Screen.height * 0.12f + UiTheme.S(48f), Screen.width, UiTheme.S(32f)), "Press E (or Y) to spin a cocoon and emerge as a moth", UiTheme.HudSub);
            }
        }

        private void DrawAdult(MothLifeTracker tracker)
        {
            DrawBar(Scaled(20, 50, 260, 18), tracker.ForageProgress, new Color(1f, 0.8f, 0.25f),
                $"Nectar {tracker.NectarCollected:0}/{MothRules.NectarToFinish:0}");
            MothController moth = life.LocalMoth != null ? life.LocalMoth.GetComponent<MothController>() : null;
            if (moth != null) DrawBar(Scaled(20, 76, 260, 10), moth.FlutterReadiness, new Color(0.3f, 0.6f, 1f), null);
            GUI.Label(Scaled(20, 90, 460, 30), "Hover in flowers to sip nectar", UiTheme.HudLabel);

            if (hostPlant == null || !hostPlant.MothHere || GameSession.GameplayPaused) return;
            Rect top = new Rect(0, Screen.height * 0.12f, Screen.width, UiTheme.S(50f));
            Rect line = new Rect(0, Screen.height * 0.12f + UiTheme.S(48f), Screen.width, UiTheme.S(32f));
            if (tracker.ReadyToLayEggs)
            {
                GUI.Label(top, "Host plant", UiTheme.HudBig);
                GUI.Label(line, hostPlant.LayProgress > 0f ? $"Laying eggs... {hostPlant.LayProgress * 100f:0}%" : "Hold E (or Y) to lay your eggs", UiTheme.HudSub);
            }
            else if (!tracker.HasLaidEggs)
            {
                GUI.Label(line, $"Sip {MothRules.NectarToFinish - tracker.NectarCollected:0} more nectar before laying eggs here", UiTheme.HudSub);
            }
        }

        private void DrawMilestone(ref float y, string name, bool done)
        {
            GUI.Label(Scaled(20, y, 360, 26), (done ? "[x] " : "[ ] ") + name, UiTheme.HudLabel);
            y += 26f;
        }

        /// <summary>A rectangle in reference pixels from the top left corner.</summary>
        private static Rect Scaled(float x, float y, float width, float height) =>
            new Rect(UiTheme.S(x), UiTheme.S(y), UiTheme.S(width), UiTheme.S(height));

        private static void DrawBar(Rect rect, float fill, Color color, string caption)
        {
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.5f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(fill), rect.height), Texture2D.whiteTexture);
            GUI.color = old;
            if (caption != null) GUI.Label(new Rect(rect.xMax + UiTheme.S(10f), rect.y - UiTheme.S(4f), UiTheme.S(240f), UiTheme.S(28f)), caption, UiTheme.HudCaption);
        }
    }
}
