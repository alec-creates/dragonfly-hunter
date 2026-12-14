using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Decides which screen is up: Main Menu, Settings, Controls, the life recap, Species Select, Pause, or none
    /// (live play). Every IMGUI screen draws only while it is <see cref="Current"/>, so they cannot overlap, and the
    /// order is fixed: Main Menu, then the recap of a life that ended, then Species Select, then the marsh.
    /// Plain C# so the transitions can be tested without a scene. A transition that is not allowed from the current
    /// screen returns false and changes nothing.
    /// </summary>
    public sealed class ScreenFlow
    {
        /// <summary>The screen up now, or <see cref="MenuScreen.None"/> during play.</summary>
        public MenuScreen Current { get; private set; }

        /// <summary>
        /// Where Settings or Controls was opened from (Main Menu or Pause), so Back returns there.
        /// <see cref="MenuScreen.None"/> on every other screen.
        /// </summary>
        public MenuScreen Origin { get; private set; }

        /// <summary>Raised once per real change, with the new screen.</summary>
        public event Action<MenuScreen> Changed;

        /// <summary>The Main Menu, or Settings or Controls opened from it.</summary>
        public bool InMainMenu => Current == MenuScreen.MainMenu || IsSubPage && Origin == MenuScreen.MainMenu;

        /// <summary>The pause menu, or Settings or Controls opened from it.</summary>
        public bool InPause => Current == MenuScreen.Pause || IsSubPage && Origin == MenuScreen.Pause;

        /// <summary>True when the world should hold still: a menu or a card that owns the screen, other than Pause.</summary>
        public bool HoldsGameplay =>
            Current == MenuScreen.Recap || Current == MenuScreen.SpeciesSelect || InMainMenu;

        private bool IsSubPage => Current == MenuScreen.Settings || Current == MenuScreen.Controls;

        /// <summary>Launch and Leave Marsh land here. Allowed from any screen.</summary>
        public bool ShowMainMenu() => Set(MenuScreen.MainMenu, MenuScreen.None);

        public bool OpenSettings() => OpenSubPage(MenuScreen.Settings);

        public bool OpenControls() => OpenSubPage(MenuScreen.Controls);

        /// <summary>Settings or Controls go back to where they were opened; Pause resumes play.</summary>
        public bool Back()
        {
            if (IsSubPage) return Set(Origin, MenuScreen.None);
            if (Current == MenuScreen.Pause) return Set(MenuScreen.None, MenuScreen.None);
            return false;
        }

        /// <summary>
        /// Play pressed on the Main Menu: the recap of the last life first when one is pending, then Species Select
        /// when the lineage needs a species, otherwise straight into the marsh.
        /// </summary>
        public bool Play(bool recapPending, bool needsSpecies)
        {
            if (Current != MenuScreen.MainMenu) return false;
            MenuScreen next = recapPending ? MenuScreen.Recap : needsSpecies ? MenuScreen.SpeciesSelect : MenuScreen.None;
            return Set(next, MenuScreen.None);
        }

        /// <summary>A life ended during play (also while the pause menu or its pages are open, online).</summary>
        public bool ShowRecap()
        {
            if (Current != MenuScreen.None && !InPause) return false;
            return Set(MenuScreen.Recap, MenuScreen.None);
        }

        /// <summary>Recap done. The caller decides what comes next (Species Select or straight back into play).</summary>
        public bool ContinueRecap() => Current == MenuScreen.Recap && Set(MenuScreen.None, MenuScreen.None);

        public bool ShowSpeciesSelect() => Current == MenuScreen.None && Set(MenuScreen.SpeciesSelect, MenuScreen.None);

        public bool SpeciesPicked() => Current == MenuScreen.SpeciesSelect && Set(MenuScreen.None, MenuScreen.None);

        public bool OpenPause() => Current == MenuScreen.None && Set(MenuScreen.Pause, MenuScreen.None);

        public bool Resume() => Current == MenuScreen.Pause && Set(MenuScreen.None, MenuScreen.None);

        public bool LeaveMarsh() => Current == MenuScreen.Pause && Set(MenuScreen.MainMenu, MenuScreen.None);

        private bool OpenSubPage(MenuScreen page)
        {
            if (Current != MenuScreen.MainMenu && Current != MenuScreen.Pause) return false;
            return Set(page, Current);
        }

        private bool Set(MenuScreen next, MenuScreen origin)
        {
            if (Current == next && Origin == origin) return false;
            Current = next;
            Origin = origin;
            Changed?.Invoke(next);
            return true;
        }
    }
}
