using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class ScreenFlowTests
    {
        private static ScreenFlow AtMainMenu()
        {
            var flow = new ScreenFlow();
            flow.ShowMainMenu();
            return flow;
        }

        [Test]
        public void Launch_ShowsTheMainMenu()
        {
            var flow = new ScreenFlow();

            Assert.IsTrue(flow.ShowMainMenu());

            Assert.AreEqual(MenuScreen.MainMenu, flow.Current);
        }

        [Test]
        public void PlayWithARecap_ShowsRecapThenSpeciesSelectThenPlay()
        {
            ScreenFlow flow = AtMainMenu();

            Assert.IsTrue(flow.Play(true, true));
            Assert.AreEqual(MenuScreen.Recap, flow.Current);

            Assert.IsTrue(flow.ContinueRecap());
            Assert.AreEqual(MenuScreen.None, flow.Current);

            Assert.IsTrue(flow.ShowSpeciesSelect());
            Assert.AreEqual(MenuScreen.SpeciesSelect, flow.Current);

            Assert.IsTrue(flow.SpeciesPicked());
            Assert.AreEqual(MenuScreen.None, flow.Current);
        }

        [Test]
        public void PlayWithoutARecap_GoesStraightToSpeciesSelectOrIntoTheMarsh()
        {
            ScreenFlow needsSpecies = AtMainMenu();
            needsSpecies.Play(false, true);
            Assert.AreEqual(MenuScreen.SpeciesSelect, needsSpecies.Current);

            ScreenFlow ready = AtMainMenu();
            ready.Play(false, false);
            Assert.AreEqual(MenuScreen.None, ready.Current);
        }

        [Test]
        public void SettingsAndControls_BackReturnsToWhereTheyOpenedFrom()
        {
            ScreenFlow flow = AtMainMenu();
            Assert.IsTrue(flow.OpenSettings());
            Assert.AreEqual(MenuScreen.Settings, flow.Current);
            Assert.IsTrue(flow.Back());
            Assert.AreEqual(MenuScreen.MainMenu, flow.Current);
            Assert.IsTrue(flow.OpenControls());
            Assert.IsTrue(flow.Back());
            Assert.AreEqual(MenuScreen.MainMenu, flow.Current);

            flow.Play(false, false);
            Assert.IsTrue(flow.OpenPause());
            Assert.IsTrue(flow.OpenSettings());
            Assert.IsTrue(flow.Back());
            Assert.AreEqual(MenuScreen.Pause, flow.Current);
            Assert.IsTrue(flow.OpenControls());
            Assert.IsTrue(flow.Back());
            Assert.AreEqual(MenuScreen.Pause, flow.Current);
            Assert.IsTrue(flow.Back());
            Assert.AreEqual(MenuScreen.None, flow.Current);
        }

        [Test]
        public void OpenPause_OnlyFromLivePlay()
        {
            ScreenFlow flow = AtMainMenu();
            Assert.IsFalse(flow.OpenPause());
            Assert.AreEqual(MenuScreen.MainMenu, flow.Current);

            flow.Play(true, false);
            Assert.IsFalse(flow.OpenPause());
            Assert.AreEqual(MenuScreen.Recap, flow.Current);

            flow.ContinueRecap();
            Assert.IsTrue(flow.OpenPause());
            Assert.IsFalse(flow.OpenPause());
            Assert.AreEqual(MenuScreen.Pause, flow.Current);
        }

        [Test]
        public void Resume_ReturnsToPlay_AndLeaveMarshReturnsToTheMainMenu()
        {
            ScreenFlow flow = AtMainMenu();
            flow.Play(false, false);
            flow.OpenPause();
            Assert.IsTrue(flow.Resume());
            Assert.AreEqual(MenuScreen.None, flow.Current);

            flow.OpenPause();
            Assert.IsTrue(flow.LeaveMarsh());
            Assert.AreEqual(MenuScreen.MainMenu, flow.Current);
        }

        [Test]
        public void ALifeEndingInPlay_ShowsTheRecap_EvenOverThePauseMenu()
        {
            ScreenFlow live = AtMainMenu();
            live.Play(false, false);
            Assert.IsTrue(live.ShowRecap());
            Assert.AreEqual(MenuScreen.Recap, live.Current);

            ScreenFlow paused = AtMainMenu();
            paused.Play(false, false);
            paused.OpenPause();
            paused.OpenSettings();
            Assert.IsTrue(paused.ShowRecap());
            Assert.AreEqual(MenuScreen.Recap, paused.Current);
            Assert.IsFalse(paused.InPause);
        }

        [Test]
        public void InvalidTransitions_ReturnFalseAndChangeNothing()
        {
            var flow = new ScreenFlow();
            var seen = new List<MenuScreen>();
            flow.Changed += seen.Add;

            Assert.IsFalse(flow.OpenSettings());
            Assert.IsFalse(flow.Back());
            Assert.IsFalse(flow.Play(true, true));
            Assert.IsFalse(flow.ContinueRecap());
            Assert.IsFalse(flow.SpeciesPicked());
            Assert.IsFalse(flow.Resume());
            Assert.IsFalse(flow.LeaveMarsh());
            Assert.AreEqual(MenuScreen.None, flow.Current);

            flow.ShowMainMenu();
            seen.Clear();
            Assert.IsFalse(flow.Back());
            Assert.IsFalse(flow.ShowRecap());
            Assert.IsFalse(flow.ShowSpeciesSelect());
            Assert.IsFalse(flow.ContinueRecap());
            Assert.IsFalse(flow.Resume());
            Assert.IsFalse(flow.ShowMainMenu());
            Assert.AreEqual(MenuScreen.MainMenu, flow.Current);
            Assert.IsEmpty(seen);
        }

        [Test]
        public void SettingsOpenedFromSettings_IsRefused()
        {
            ScreenFlow flow = AtMainMenu();
            flow.OpenSettings();

            Assert.IsFalse(flow.OpenControls());
            Assert.AreEqual(MenuScreen.Settings, flow.Current);
            Assert.IsTrue(flow.Back());
            Assert.AreEqual(MenuScreen.MainMenu, flow.Current);
        }

        [Test]
        public void Changed_FiresOncePerRealChange()
        {
            var flow = new ScreenFlow();
            var seen = new List<MenuScreen>();
            flow.Changed += seen.Add;

            flow.ShowMainMenu();
            flow.ShowMainMenu();
            flow.OpenSettings();
            flow.Back();
            flow.Play(true, false);
            flow.ContinueRecap();

            CollectionAssert.AreEqual(
                new[] { MenuScreen.MainMenu, MenuScreen.Settings, MenuScreen.MainMenu, MenuScreen.Recap, MenuScreen.None },
                seen);
        }

        [Test]
        public void HoldsGameplay_IsTrueForMenusAndCards_ButNotForPauseOrPlay()
        {
            ScreenFlow flow = AtMainMenu();
            Assert.IsTrue(flow.HoldsGameplay);
            flow.OpenSettings();
            Assert.IsTrue(flow.HoldsGameplay);

            flow.Back();
            flow.Play(true, true);
            Assert.IsTrue(flow.HoldsGameplay);
            flow.ContinueRecap();
            Assert.IsFalse(flow.HoldsGameplay);
            flow.ShowSpeciesSelect();
            Assert.IsTrue(flow.HoldsGameplay);
            flow.SpeciesPicked();

            flow.OpenPause();
            Assert.IsFalse(flow.HoldsGameplay);
            flow.OpenSettings();
            Assert.IsFalse(flow.HoldsGameplay);
        }
    }
}
