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

        private GUIStyle label;
        private GUIStyle big;
        private GUIStyle sub;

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

            label ??= new GUIStyle(GUI.skin.label) { fontSize = 20 };
            big ??= new GUIStyle(GUI.skin.label) { fontSize = 36, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            sub ??= new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter };

            int generation = GameSession.Exists ? GameSession.Instance.Generation : 1;
            GUI.Label(new Rect(20, 16, 400, 30), $"Moth  ·  Generation {generation}", label);
            GUI.Label(new Rect(20, 44, 400, 30), $"Evolution points: {run.EvolutionPoints}", label);

            MothLifeTracker tracker = life.Tracker;
            if (IsLarva) DrawLarva(run);
            else DrawAdult(tracker);

            float y = 150f;
            DrawMilestone(ref y, "Larva fed", tracker.HasFedLarva);
            DrawMilestone(ref y, "Rare bloom", tracker.HasRareBloom);
            DrawMilestone(ref y, "Evaded a predator", tracker.HasEvadedPredator);
            DrawMilestone(ref y, "Host plant", tracker.HasHostPlant);

            FlightHUD.DrawQuickTestBadge(label);

            if (!string.IsNullOrEmpty(life.LastNews) && Time.unscaledTime - life.LastNewsTime < 2.5f)
                GUI.Label(new Rect(0, Screen.height * 0.22f, Screen.width, 34), life.LastNews, sub);
        }

        private void DrawLarva(RunState run)
        {
            DrawBar(new Rect(20, 78, 260, 18), run.GrowthNormalized, new Color(0.45f, 0.8f, 0.3f), run.MoltLabel);
            if (larva != null) DrawBar(new Rect(20, 104, 260, 10), larva.ScurryReadiness, new Color(0.3f, 0.6f, 1f), null);
            GUI.Label(new Rect(20, 118, 420, 30), "Crawl over leaves to eat", label);

            if (run.ReadyToMolt && !run.IsDead && !GameSession.GameplayPaused)
            {
                GUI.Label(new Rect(0, Screen.height * 0.12f, Screen.width, 50), "Ready to pupate!", big);
                GUI.Label(new Rect(0, Screen.height * 0.12f + 48, Screen.width, 32), "Press E (or Y) to spin a cocoon and emerge as a moth", sub);
            }
        }

        private void DrawAdult(MothLifeTracker tracker)
        {
            DrawBar(new Rect(20, 78, 260, 18), tracker.ForageProgress, new Color(1f, 0.8f, 0.25f),
                $"Nectar {tracker.NectarCollected:0}/{MothRules.NectarToFinish:0}");
            MothController moth = life.LocalMoth != null ? life.LocalMoth.GetComponent<MothController>() : null;
            if (moth != null) DrawBar(new Rect(20, 104, 260, 10), moth.FlutterReadiness, new Color(0.3f, 0.6f, 1f), null);
            GUI.Label(new Rect(20, 118, 460, 30), "Hover in flowers to sip nectar", label);

            if (hostPlant == null || !hostPlant.MothHere || GameSession.GameplayPaused) return;
            Rect top = new Rect(0, Screen.height * 0.12f, Screen.width, 50);
            Rect line = new Rect(0, Screen.height * 0.12f + 48, Screen.width, 32);
            if (tracker.ReadyToLayEggs)
            {
                GUI.Label(top, "Host plant", big);
                GUI.Label(line, hostPlant.LayProgress > 0f ? $"Laying eggs... {hostPlant.LayProgress * 100f:0}%" : "Hold E (or Y) to lay your eggs", sub);
            }
            else if (!tracker.HasLaidEggs)
            {
                GUI.Label(line, $"Sip {MothRules.NectarToFinish - tracker.NectarCollected:0} more nectar before laying eggs here", sub);
            }
        }

        private void DrawMilestone(ref float y, string name, bool done)
        {
            GUI.Label(new Rect(20, y, 360, 26), (done ? "[x] " : "[ ] ") + name, label);
            y += 26f;
        }

        private static void DrawBar(Rect rect, float fill, Color color, string caption)
        {
            Color old = GUI.color;
            GUI.color = new Color(0f, 0f, 0f, 0.5f);
            GUI.DrawTexture(rect, Texture2D.whiteTexture);
            GUI.color = color;
            GUI.DrawTexture(new Rect(rect.x, rect.y, rect.width * Mathf.Clamp01(fill), rect.height), Texture2D.whiteTexture);
            GUI.color = old;
            if (caption != null) GUI.Label(new Rect(rect.xMax + 10f, rect.y - 4f, 240f, 28f), caption);
        }
    }
}
