using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// Opens Species Select when a new lineage begins in the juvenile stage (first play, or after a death), before the
    /// nymph can move. The pick is saved on the lineage and carries through molting and every hatch. After a death the
    /// species just played is offered first ("Keep", or R), so swapping is a choice and keeping is one key.
    /// The pond holds still through <see cref="GameSession.ChoosingSpecies"/> rather than time scale, so an online
    /// marsh keeps running for everyone else. Created automatically and kept across scene loads.
    /// </summary>
    public class LineageSpeciesPicker : MonoBehaviour
    {
        private const float PanelWidth = 840f;
        private const float PanelHeight = 400f;

        private readonly SpeciesSelectPanel panel = new SpeciesSelectPanel();
        private bool holding;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("LineageSpeciesPicker");
            go.AddComponent<LineageSpeciesPicker>();
            DontDestroyOnLoad(go);
        }

        /// <summary>Only species with a juvenile body can start a lineage: the dragonfly nymph and the moth larva.</summary>
        private static bool HasJuvenile(SpeciesId species) => species == SpeciesId.Dragonfly || species == SpeciesId.Moth;

        private static bool NeedsPick
        {
            get
            {
                if (!GameSession.Exists) return false;
                GameSession session = GameSession.Instance;
                LineageData lineage = session.Lineage;
                if (session.InAdultStage || session.IsTransitioning || lineage.SpeciesChosen || lineage.Generation > 1) return false;
                return RunState.Instance != null && !RunState.Instance.IsDead;
            }
        }

        private static SpeciesId? Previous
        {
            get
            {
                SpeciesId? previous = GameSession.Instance.PreviousLineageSpecies;
                return previous.HasValue && HasJuvenile(previous.Value) ? previous : null;
            }
        }

        private void Update()
        {
            bool needs = NeedsPick;
            if (needs != holding)
            {
                holding = needs;
                // Hold the pond until the pick, so the fish waits for the player.
                if (GameSession.Exists) GameSession.Instance.ChoosingSpecies = needs;
            }
            if (!holding || !CommonInput.RestartPressed) return;
            SpeciesId? previous = Previous;
            if (previous.HasValue) Choose(previous.Value);
        }

        private void OnDestroy()
        {
            if (holding && GameSession.Exists) GameSession.Instance.ChoosingSpecies = false;
        }

        private void OnGUI()
        {
            if (!holding || !NeedsPick) return;
            GUI.depth = -60;
            GameSession session = GameSession.Instance;
            var area = new Rect((Screen.width - PanelWidth) / 2f, Screen.height * 0.18f, PanelWidth, PanelHeight);
            if (panel.Draw(area, "Choose your species", session.Account, HasJuvenile, session.SaveAccount, Previous, out SpeciesId picked))
                Choose(picked);
        }

        private static void Choose(SpeciesId species)
        {
            GameSession session = GameSession.Instance;
            session.Lineage.ChooseSpecies(species);
            session.SaveAccount();
        }
    }
}
