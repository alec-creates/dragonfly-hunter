using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// Species Select for a new lineage, drawn only while <see cref="ScreenFlow"/> says it is the screen up (after Play,
    /// or after a recap Continue), before the nymph can move. The pick is saved on the lineage and carries through
    /// molting and every hatch. After a death the species just played is offered first ("Keep", or R), so swapping is a
    /// choice and keeping is one key. The pond holds still through <see cref="GameSession.GameplayPaused"/> rather than
    /// time scale, so an online marsh keeps running for everyone else. Created automatically and kept across scene loads.
    /// </summary>
    public class LineageSpeciesPicker : MonoBehaviour
    {
        private readonly SpeciesSelectPanel panel = new SpeciesSelectPanel();
        private readonly UiNav nav = new UiNav();
        private bool wasUp;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("LineageSpeciesPicker");
            go.AddComponent<LineageSpeciesPicker>();
            DontDestroyOnLoad(go);
        }

        /// <summary>Only species with a juvenile body can start a lineage: the dragonfly nymph and the moth larva.</summary>
        private static bool HasJuvenile(SpeciesId species) => species == SpeciesId.Dragonfly || species == SpeciesId.Moth;

        private static bool IsUp => GameSession.Exists && GameSession.Instance.Screens.Current == MenuScreen.SpeciesSelect;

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
            bool up = IsUp;
            if (up != wasUp)
            {
                wasUp = up;
                if (up) nav.Reset();
            }
            if (!up) return;
            nav.Poll();
            if (!CommonInput.RestartPressed) return;
            SpeciesId? previous = Previous;
            if (previous.HasValue) Choose(previous.Value);
        }

        private void OnGUI()
        {
            if (!IsUp) return;
            UiTheme.Begin();
            GUI.depth = -60;
            UiTheme.Dim(0.62f);
            GameSession session = GameSession.Instance;
            if (panel.Draw(nav, "Choose your species", session.Account, HasJuvenile, session.SaveAccount, Previous, out SpeciesId picked))
                Choose(picked);
        }

        private static void Choose(SpeciesId species)
        {
            GameSession session = GameSession.Instance;
            session.Lineage.ChooseSpecies(species);
            session.SaveAccount();
            session.Screens.SpeciesPicked();
        }
    }
}
