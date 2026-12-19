using System.Collections.Generic;
using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// Species Select, drawn only while <see cref="ScreenFlow"/> says it is the screen up (after every Play from the main
    /// menu, or after a recap Continue for a new lineage), before the juvenile can move. The pick is saved on the lineage
    /// and carries through molting and every hatch. The species played last (the lineage's own, or after a death the one
    /// that died) is marked and focused first ("Keep", or R), so swapping is a choice and keeping is one key. Picking a species opens its loadout page (<see cref="BlueprintLoadoutPanel"/>): the
    /// default model or any saved Creature Editor build of that species, so hatching takes two clicks. Picking a card saves
    /// the species, makes that build the species' run loadout (<see cref="BlueprintRunLoadout.Select"/>, which never
    /// touches the build's file) and hatches; stats then follow it through <see cref="GameSession.LocalBuild"/>. Choose
    /// Parts opens the slot screen (<see cref="PartSlotPanel"/>) on the default model, whose Spawn saves the species and the
    /// slot build together. Back (or Esc) steps back a page.
    /// The pond holds still through <see cref="GameSession.GameplayPaused"/> rather than time scale, so an online marsh
    /// keeps running for everyone else. Both pages are the one Species Select screen, so they never overlap another.
    /// Created automatically and kept across scene loads.
    /// </summary>
    public class LineageSpeciesPicker : MonoBehaviour
    {
        private readonly SpeciesSelectPanel panel = new SpeciesSelectPanel();
        private readonly BlueprintLoadoutPanel loadouts = new BlueprintLoadoutPanel();
        private readonly PartSlotPanel slots = new PartSlotPanel();
        private readonly UiNav nav = new UiNav();
        private bool wasUp;
        private Page page;

        private enum Page { Species, Loadout, Parts }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            var go = new GameObject("LineageSpeciesPicker");
            go.AddComponent<LineageSpeciesPicker>();
            DontDestroyOnLoad(go);
        }

        /// <summary>Only species with a juvenile body can start a lineage (<see cref="JuvenileCatalog"/>).</summary>
        private static bool HasJuvenile(SpeciesId species) => JuvenileCatalog.Has(species);

        private static bool IsUp => GameSession.Exists && GameSession.Instance.Screens.Current == MenuScreen.SpeciesSelect;

        private static SpeciesId? Previous
        {
            get
            {
                LineageData lineage = GameSession.Instance.Lineage;
                SpeciesId? previous = lineage.SpeciesChosen ? lineage.SpeciesId : GameSession.Instance.PreviousLineageSpecies;
                return previous.HasValue && HasJuvenile(previous.Value) ? previous : null;
            }
        }

        // The species cards are the page's nav items in catalog order, so the last species' card is its catalog index.
        private static int PreviousFocus
        {
            get
            {
                SpeciesId? previous = Previous;
                SpeciesDefinition[] all = SpeciesCatalog.All;
                for (int i = 0; previous.HasValue && i < all.Length; i++)
                    if (all[i].Id == previous.Value) return i;
                return 0;
            }
        }

        private void Update()
        {
            bool up = IsUp;
            if (up != wasUp)
            {
                wasUp = up;
                page = Page.Species;
                if (up) nav.Reset(PreviousFocus);
            }
            if (!up) return;
            nav.Poll();
            if (page == Page.Parts)
            {
                if (nav.BackPressed) ShowLoadouts(slots.Species);
                return;
            }
            if (page == Page.Loadout)
            {
                if (nav.BackPressed) ShowSpecies();
                return;
            }
            if (!CommonInput.RestartPressed) return;
            SpeciesId? previous = Previous;
            if (previous.HasValue) ShowLoadouts(previous.Value);
        }

        private void OnGUI()
        {
            if (!IsUp) return;
            UiTheme.Begin();
            GUI.depth = -60;
            UiTheme.Dim(0.62f);
            GameSession session = GameSession.Instance;
            if (page == Page.Parts)
            {
                PartSlotPanel.Result result = slots.Draw(nav, session.Parts);
                if (result == PartSlotPanel.Result.Back) ShowLoadouts(slots.Species);
                else if (result == PartSlotPanel.Result.Spawn) Spawn();
                return;
            }
            if (page == Page.Loadout)
            {
                switch (loadouts.Draw(nav, !NetSession.IsActive))
                {
                    case BlueprintLoadoutPanel.Result.Back: ShowSpecies(); break;
                    case BlueprintLoadoutPanel.Result.Hatch: Hatch(loadouts.Species, loadouts.PickedKey); break;
                    case BlueprintLoadoutPanel.Result.ChooseParts: ShowParts(loadouts.Species); break;
                    case BlueprintLoadoutPanel.Result.Customize: Customize(); break;
                }
                return;
            }
            if (panel.Draw(nav, "Choose your species", session.Account, HasJuvenile, session.SaveAccount, Previous, out SpeciesId picked))
                ShowLoadouts(picked);
        }

        private void ShowLoadouts(SpeciesId species)
        {
            GameSession session = GameSession.Instance;
            var slotIds = new List<string>(PartCatalog.SlotCount);
            session.Parts.LoadLoadout(session.Lineage, species).Build.CopyPartIds(slotIds);
            CreatureBuildStore store = CreatureBuildStore.AtPersistentData();
            loadouts.Open(species, BlueprintRunLoadout.Options(store, species, slotIds, UnlockClaim.From(session.Parts)),
                BlueprintRunLoadout.SelectedKey(store, species));
            page = Page.Loadout;
            nav.Reset(loadouts.FirstFocus);
        }

        private void ShowParts(SpeciesId species)
        {
            GameSession session = GameSession.Instance;
            slots.Open(session.Parts.LoadLoadout(session.Lineage, species).Build);
            page = Page.Parts;
            nav.Reset();
        }

        private void ShowSpecies()
        {
            page = Page.Species;
            nav.Reset(PreviousFocus);
        }

        /// <summary>The second click: <paramref name="key"/> (empty for the default model) becomes the run loadout, then hatch.</summary>
        private void Hatch(SpeciesId species, string key)
        {
            GameSession session = GameSession.Instance;
            if (!BlueprintRunLoadout.Select(CreatureBuildStore.AtPersistentData(), species, key))
            {
                // The file went away since the page opened: list what is there now.
                ShowLoadouts(species);
                return;
            }
            session.Lineage.ChooseSpecies(species);
            session.RefreshLocalBuild();
            session.SaveAccount();
            session.Screens.SpeciesPicked();
        }

        private void Spawn()
        {
            GameSession session = GameSession.Instance;
            // Hand-picked slot parts play on the default model.
            BlueprintRunLoadout.Select(CreatureBuildStore.AtPersistentData(), slots.Species, "");
            session.Lineage.ChooseSpecies(slots.Species);
            session.ChooseBuild(slots.Chosen);
            session.Screens.SpeciesPicked();
        }

        /// <summary>Opens the Creature Editor. Offline only: the marsh is left, and Play from the menu comes back here.</summary>
        private static void Customize()
        {
            if (NetSession.IsActive) return;
            GameSession.Instance.Screens.ShowMainMenu();
            SceneManager.LoadScene(CreatureEditorScreen.SceneName);
        }
    }
}
