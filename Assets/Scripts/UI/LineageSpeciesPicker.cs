using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// Species Select, drawn only while <see cref="ScreenFlow"/> says it is the screen up (after every Play from the main
    /// menu and after every recap Continue), before the juvenile can move. The pick is saved on the lineage and lasts for
    /// that life; the next generation opens this again, so a morph just unlocked can be worn. The species
    /// played last (the lineage's own, or after a death the one
    /// that died) is marked and focused first ("Keep", or R), so swapping is a choice and keeping is one key. Picking a
    /// species opens its hatch page (<see cref="HatchPanel"/>), whose Hatch saves the species and starts the life; Back
    /// (or Esc) returns to the cards.
    /// The pond holds still through <see cref="GameSession.GameplayPaused"/> rather than time scale, so an online marsh
    /// keeps running for everyone else. Both pages are the one Species Select screen, so they never overlap another.
    /// Created automatically and kept across scene loads.
    /// </summary>
    public class LineageSpeciesPicker : MonoBehaviour
    {
        private readonly SpeciesSelectPanel panel = new SpeciesSelectPanel();
        private readonly HatchPanel hatch = new HatchPanel();
        private readonly UiNav nav = new UiNav();
        private bool wasUp;
        private bool hatching;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("LineageSpeciesPicker");
            go.AddComponent<LineageSpeciesPicker>();
            DontDestroyOnLoad(go);
        }

        private static bool IsUp => GameSession.Exists && GameSession.Instance.Screens.Current == MenuScreen.SpeciesSelect;

        private static SpeciesId? Previous
        {
            get
            {
                LineageData lineage = GameSession.Instance.Lineage;
                // An old save can be generations in without the chosen flag.
                bool played = lineage.SpeciesChosen || lineage.Generation > 1;
                SpeciesId? previous = played ? lineage.SpeciesId : GameSession.Instance.PreviousLineageSpecies;
                return previous.HasValue && SpeciesCatalog.IsSelectable(previous.Value) ? previous : null;
            }
        }

        // The species cards are the page's nav items in the order Species Select offers them.
        private static int PreviousFocus
        {
            get
            {
                SpeciesId? previous = Previous;
                return previous.HasValue ? SpeciesCatalog.SelectableIndexOf(previous.Value) : 0;
            }
        }

        private void Update()
        {
            bool up = IsUp;
            if (up != wasUp)
            {
                wasUp = up;
                if (up) ShowSpecies(PreviousFocus);
            }
            if (!up) return;
            nav.Poll();
            if (hatching)
            {
                if (nav.BackPressed) BackToSpecies();
                return;
            }
            if (!CommonInput.RestartPressed) return;
            SpeciesId? previous = Previous;
            if (previous.HasValue) ShowHatch(previous.Value);
        }

        private void OnGUI()
        {
            if (!IsUp) return;
            UiTheme.Begin();
            GUI.depth = -60;
            UiTheme.Dim(0.62f);
            GameSession session = GameSession.Instance;
            if (!hatching)
            {
                if (panel.Draw(nav, "Choose your species", Previous, out SpeciesId picked)) ShowHatch(picked);
                return;
            }
            switch (hatch.Draw(nav, session.Bloodline, session.SaveBloodline))
            {
                case HatchPanel.Result.Back: BackToSpecies(); break;
                case HatchPanel.Result.Hatch: Hatch(hatch.Species); break;
            }
        }

        private void ShowSpecies(int focus)
        {
            hatching = false;
            nav.Reset(focus);
        }

        private void BackToSpecies() => ShowSpecies(SpeciesCatalog.SelectableIndexOf(hatch.Species));

        private void ShowHatch(SpeciesId species)
        {
            hatch.Open(species, GameSession.Instance.Bloodline);
            hatching = true;
            nav.Reset(hatch.FirstFocus);
        }

        private static void Hatch(SpeciesId species)
        {
            GameSession session = GameSession.Instance;
            session.Lineage.ChooseSpecies(species);
            session.SaveProgress();
            session.Screens.SpeciesPicked();
        }
    }
}
