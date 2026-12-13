using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// Opens Species Select when a new lineage begins in the larva stage (first play, or after a death), before the
    /// larva can move. The pick is saved on the lineage and carries through molting and every hatch. Online marshes
    /// pick at spawn instead, since they have no larva stage yet. Created automatically and kept across scene
    /// loads, like <see cref="RunScreens"/>.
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

        /// <summary>Only species with a larva body can start a lineage. The dragonfly nymph is the only one so far.</summary>
        private static bool HasLarva(SpeciesId species) => species == SpeciesId.Dragonfly;

        private static bool NeedsPick
        {
            get
            {
                if (!GameSession.Exists) return false;
                GameSession session = GameSession.Instance;
                LineageData lineage = session.Lineage;
                if (session.InAdultScene || session.IsTransitioning || lineage.SpeciesChosen || lineage.Generation > 1) return false;
                return RunState.Instance != null && !RunState.Instance.IsDead;
            }
        }

        private void Update()
        {
            bool needs = NeedsPick;
            if (needs == holding) return;
            holding = needs;
            // Freeze the pond until the pick, so the fish and the hunger clock wait for the player.
            Time.timeScale = needs ? 0f : 1f;
        }

        private void OnDestroy()
        {
            if (holding) Time.timeScale = 1f;
        }

        private void OnGUI()
        {
            if (!holding || !NeedsPick) return;
            GUI.depth = -60;
            GameSession session = GameSession.Instance;
            var area = new Rect((Screen.width - PanelWidth) / 2f, Screen.height * 0.18f, PanelWidth, PanelHeight);
            if (!panel.Draw(area, "Choose your species", session.Account, HasLarva, session.SaveAccount, null, out SpeciesId picked))
                return;

            session.Lineage.ChooseSpecies(picked);
            session.SaveAccount();
        }
    }
}
