using DragonflyHunter.Core;
using DragonflyHunter.Nymph;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// IMGUI HUD for the mantis nymph, in the moth HUD's style: generation, growth toward the molt, the
    /// camouflage charge (and whether it is hidden or in the reeds), grab and scuttle readiness, and the molt prompt.
    /// Interact molts a grown nymph standing in the reeds. The live marsh switches it on only for the mantis nymph stage.
    /// </summary>
    public class MantisNymphHUD : MonoBehaviour
    {
        private static readonly Color GrowthColor = new Color(0.45f, 0.8f, 0.3f);
        private static readonly Color CamouflageColor = new Color(0.55f, 0.80f, 0.35f);
        private static readonly Color ReadyColor = new Color(0.3f, 0.6f, 1f);

        [SerializeField] private MantisNymphController nymph;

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

            JuvenileDefinition juvenile = JuvenileCatalog.Get(SpeciesId.PrayingMantis);
            int generation = GameSession.Exists ? GameSession.Instance.Generation : 1;
            GUI.Label(Scaled(20, 16, 420, 30), $"{juvenile.Name}  ·  Generation {generation}", UiTheme.HudLabel);

            MantisNymphHunt hunt = nymph.Hunt;
            DrawBar(Scaled(20, 50, 260, 18), run.GrowthNormalized, GrowthColor, run.MoltLabel);
            DrawBar(Scaled(20, 76, 260, 12), hunt.Camouflage, CamouflageColor, hunt.IsHidden ? "Hidden" : "Camouflage");
            DrawBar(Scaled(20, 96, 125, 8), hunt.GrabReadiness, ReadyColor, null);
            DrawBar(Scaled(155, 96, 125, 8), nymph.ScuttleReadiness, ReadyColor, null);
            string where = hunt.InReeds ? "In the reeds. Hold still and let prey come close" : "Out in the open: prey sees you coming";
            GUI.Label(Scaled(20, 110, 560, 30), where, UiTheme.HudLabel);
            GUI.Label(Scaled(20, 136, 560, 30), "Space or click to grab  ·  Shift to scuttle", UiTheme.HudLabel);

            FlightHUD.DrawQuickTestBadge();

            if (run.FeedbackFresh(ThreatBeat.ReedAmbush, 1.1f))
                GUI.Label(new Rect(0, Screen.height * 0.33f, Screen.width, UiTheme.S(34f)), "Ambush!", UiTheme.HudSub);

            if (!Grown || GameSession.GameplayPaused) return;
            GUI.Label(new Rect(0, Screen.height * 0.12f, Screen.width, UiTheme.S(50f)), "Ready to molt!", UiTheme.HudBig);
            GUI.Label(new Rect(0, Screen.height * 0.12f + UiTheme.S(48f), Screen.width, UiTheme.S(32f)),
                hunt.InReeds ? "Press E (or Y) to climb a reed stem and molt into an adult mantis" : "Go back into the reeds to molt", UiTheme.HudSub);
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
