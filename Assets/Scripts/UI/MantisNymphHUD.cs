using DragonflyHunter.Core;
using DragonflyHunter.Nymph;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// IMGUI HUD for the mantis nymph, in the moth HUD's style: generation, Evolution Points, growth toward the molt, the
    /// camouflage charge (and whether it is hidden or in the reeds), grab and scuttle readiness, and the molt prompt.
    /// Interact molts a grown nymph standing in the reeds. The live marsh switches it on only for the mantis nymph stage.
    /// </summary>
    public class MantisNymphHUD : MonoBehaviour
    {
        private static readonly Color GrowthColor = new Color(0.45f, 0.8f, 0.3f);
        private static readonly Color CamouflageColor = new Color(0.55f, 0.80f, 0.35f);
        private static readonly Color ReadyColor = new Color(0.3f, 0.6f, 1f);

        [SerializeField] private MantisNymphController nymph;

        private GUIStyle label;
        private GUIStyle big;
        private GUIStyle sub;

        public void Configure(MantisNymphController body) => nymph = body;

        private bool Grown
        {
            get
            {
                RunState run = RunState.Instance;
                return run != null && !run.IsDead && run.ReadyToMolt;
            }
        }

        private void Update()
        {
            if (nymph == null || GameSession.GameplayPaused || PauseMenu.IsOpen) return;
            // A grown nymph climbs a reed stem to shed its last skin.
            if (nymph.Hunt.CanMolt(Grown) && CommonInput.InteractPressed) GameSession.Instance.Molt();
        }

        private void OnGUI()
        {
            RunState run = RunState.Instance;
            if (run == null || nymph == null) return;
            UiTheme.Begin();

            label ??= new GUIStyle(GUI.skin.label) { fontSize = 20 };
            big ??= new GUIStyle(GUI.skin.label) { fontSize = 36, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            sub ??= new GUIStyle(GUI.skin.label) { fontSize = 22, alignment = TextAnchor.MiddleCenter };

            JuvenileDefinition juvenile = JuvenileCatalog.Get(SpeciesId.PrayingMantis);
            int generation = GameSession.Exists ? GameSession.Instance.Generation : 1;
            GUI.Label(new Rect(20, 16, 420, 30), $"{juvenile.Name}  ·  Generation {generation}", label);
            GUI.Label(new Rect(20, 44, 400, 30), $"Evolution points: {run.EvolutionPoints}", label);

            MantisNymphHunt hunt = nymph.Hunt;
            DrawBar(new Rect(20, 78, 260, 18), run.GrowthNormalized, GrowthColor, run.MoltLabel);
            DrawBar(new Rect(20, 104, 260, 12), hunt.Camouflage, CamouflageColor, hunt.IsHidden ? "Hidden" : "Camouflage");
            DrawBar(new Rect(20, 124, 125, 8), hunt.GrabReadiness, ReadyColor, null);
            DrawBar(new Rect(155, 124, 125, 8), nymph.ScuttleReadiness, ReadyColor, null);
            string where = hunt.InReeds ? "In the reeds. Hold still and let prey come close" : "Out in the open: prey sees you coming";
            GUI.Label(new Rect(20, 138, 560, 30), where, label);
            GUI.Label(new Rect(20, 164, 560, 30), "Space or click to grab  ·  Shift to scuttle", label);

            FlightHUD.DrawQuickTestBadge(label);

            if (run.FeedbackFresh(ThreatBeat.ReedAmbush, 1.1f))
                GUI.Label(new Rect(0, Screen.height * 0.3f, Screen.width, 34), $"Ambush!  +{hunt.Tuning.AmbushBonusEp} EP", sub);

            if (!Grown || GameSession.GameplayPaused) return;
            GUI.Label(new Rect(0, Screen.height * 0.12f, Screen.width, 50), "Ready to molt!", big);
            GUI.Label(new Rect(0, Screen.height * 0.12f + 48, Screen.width, 32),
                hunt.InReeds ? "Press E (or Y) to climb a reed stem and molt into an adult mantis" : "Go back into the reeds to molt", sub);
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
