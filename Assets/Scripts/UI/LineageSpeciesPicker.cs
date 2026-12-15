using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// Species Select for a new lineage, drawn only while <see cref="ScreenFlow"/> says it is the screen up (after Play,
    /// or after a recap Continue), before the nymph can move. The pick is saved on the lineage and carries through
    /// molting and every hatch. After a death the species just played is offered first ("Keep", or R), so swapping is a
    /// choice and keeping is one key. Picking a species opens the slot screen (<see cref="PartSlotPanel"/>) on that
    /// species' last build; Spawn saves the species and the build together, Back (or Esc) returns to the species cards.
    /// The pond holds still through <see cref="GameSession.GameplayPaused"/> rather than time scale, so an online marsh
    /// keeps running for everyone else. Both pages are the one Species Select screen, so they never overlap another.
    /// Created automatically and kept across scene loads.
    /// </summary>
    public class LineageSpeciesPicker : MonoBehaviour
    {
        private readonly SpeciesSelectPanel panel = new SpeciesSelectPanel();
        private readonly PartSlotPanel slots = new PartSlotPanel();
        private readonly UiNav nav = new UiNav();
        private bool wasUp;
        private bool choosingParts;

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
                choosingParts = false;
                if (up) nav.Reset();
            }
            if (!up) return;
            nav.Poll();
            if (choosingParts)
            {
                if (nav.BackPressed) ShowSpecies();
                return;
            }
            if (!CommonInput.RestartPressed) return;
            SpeciesId? previous = Previous;
            if (previous.HasValue) ShowParts(previous.Value);
        }

        private void OnGUI()
        {
            if (!IsUp) return;
            UiTheme.Begin();
            GUI.depth = -60;
            UiTheme.Dim(0.62f);
            GameSession session = GameSession.Instance;
            if (choosingParts)
            {
                PartSlotPanel.Result result = slots.Draw(nav, session.Parts);
                if (result == PartSlotPanel.Result.Back) ShowSpecies();
                else if (result == PartSlotPanel.Result.Spawn) Spawn();
                return;
            }
            if (panel.Draw(nav, "Choose your species", session.Account, HasJuvenile, session.SaveAccount, Previous, out SpeciesId picked))
                ShowParts(picked);
        }

        private void ShowParts(SpeciesId species)
        {
            GameSession session = GameSession.Instance;
            slots.Open(session.Parts.LoadLoadout(session.Lineage, species).Build);
            choosingParts = true;
            nav.Reset();
        }

        private void ShowSpecies()
        {
            choosingParts = false;
            nav.Reset();
        }

        private void Spawn()
        {
            GameSession session = GameSession.Instance;
            session.Lineage.ChooseSpecies(slots.Species);
            session.ChooseBuild(slots.Chosen);
            session.Screens.SpeciesPicked();
        }
    }
}
