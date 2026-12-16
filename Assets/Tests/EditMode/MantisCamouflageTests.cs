using DragonflyHunter.Core;
using NUnit.Framework;
using static DragonflyHunter.Tests.EditMode.MantisTestSupport;

namespace DragonflyHunter.Tests.EditMode
{
    public class MantisCamouflageTests
    {
        private static MantisCamouflage Camo(PartBuild build) => new MantisCamouflage(Tuning.Camouflage, build);

        private static void Hold(MantisCamouflage camo, float seconds, bool inReeds = false)
        {
            camo.Tick(seconds, 0f, inReeds, false);
        }

        [Test]
        public void FillsWhileStillAndIsFullAfterTheFillTime()
        {
            MantisCamouflage camo = Camo(DefaultMantis);
            Assert.AreEqual(0f, camo.Level);
            Hold(camo, 1f);
            Assert.AreEqual(0.5f, camo.Level, 1e-5f);
            Assert.IsFalse(camo.IsFullyCamouflaged);
            Hold(camo, 1.1f);
            Assert.AreEqual(1f, camo.Level);
            Assert.IsTrue(camo.IsFullyCamouflaged);
        }

        [Test]
        public void DrainsFasterThanItFillsWhenMoving()
        {
            MantisCamouflage camo = Camo(DefaultMantis);
            Hold(camo, 3f);
            camo.Tick(0.5f, 3.2f, false, false);
            Assert.AreEqual(0.5f, camo.Level, 1e-5f);
            Assert.IsFalse(camo.IsFullyCamouflaged);
            camo.Tick(1f, 3.2f, false, false);
            Assert.AreEqual(0f, camo.Level);
        }

        [Test]
        public void TheStillSpeedMatchesTheAmbushTracker()
        {
            Assert.AreEqual(MantisRules.StillSpeed, Tuning.Camouflage.StillSpeed);
            MantisCamouflage camo = Camo(DefaultMantis);
            camo.Tick(1f, MantisRules.StillSpeed, false, false);
            Assert.Greater(camo.Level, 0f);
            camo.Tick(0.1f, MantisRules.StillSpeed + 0.1f, false, false);
            Assert.IsFalse(camo.IsStill);
        }

        [Test]
        public void AttackingBreaksCoverAtOnceAndKeepsItBroken()
        {
            MantisCamouflage camo = Camo(DefaultMantis);
            Hold(camo, 3f);
            Assert.IsTrue(camo.IsFullyCamouflaged);
            camo.Tick(0.01f, 0f, false, true);
            Assert.AreEqual(0f, camo.Level);
            camo.Tick(1f, 0f, false, true);
            Assert.AreEqual(0f, camo.Level, "A held grab never rebuilds cover.");

            Hold(camo, 3f);
            camo.BreakCover();
            Assert.AreEqual(0f, camo.Level);
        }

        [Test]
        public void BadTicksAreIgnored()
        {
            MantisCamouflage camo = Camo(DefaultMantis);
            Hold(camo, 1f);
            camo.Tick(float.NaN, 0f, false, false);
            camo.Tick(-1f, 0f, false, false);
            camo.Tick(float.PositiveInfinity, 0f, false, false);
            Assert.AreEqual(0.5f, camo.Level, 1e-5f);
            camo.Tick(0.1f, float.NaN, false, false);
            Assert.IsFalse(camo.IsStill, "An unreadable speed counts as moving.");
        }

        [Test]
        public void StillnessAloneLowersVisibility()
        {
            MantisCamouflage camo = Camo(DefaultMantis);
            camo.Tick(0.1f, 5f, false, false);
            float moving = camo.Visibility;
            Hold(camo, 3f);
            Assert.Less(camo.Visibility, moving);
        }

        [Test]
        public void LichenShellHidesAStillMantisMoreThanTheDefaultsButNotAMovingOne()
        {
            MantisCamouflage plain = Camo(DefaultMantis);
            MantisCamouflage lichen = Camo(Build(SpeciesId.PrayingMantis, "ma_lichen_shell"));
            Hold(plain, 3f);
            Hold(lichen, 3f);
            Assert.Less(lichen.Visibility, plain.Visibility);

            plain.Tick(0.01f, 5f, false, false);
            lichen.Tick(0.01f, 5f, false, false);
            Assert.AreEqual(plain.Visibility, lichen.Visibility, 1e-5f, "No benefit while moving.");
        }

        [Test]
        public void LeafGreenHelpsOnlyInReeds()
        {
            MantisCamouflage open = Camo(DefaultMantis);
            MantisCamouflage reeds = Camo(DefaultMantis);
            Hold(open, 3f, false);
            Hold(reeds, 3f, true);
            Assert.Less(reeds.Visibility, open.Visibility);
        }

        [Test]
        public void VisibilityNeverDropsBelowTheStatFloor()
        {
            var extreme = new MantisCamouflageTuning(0.1f, 1f, 0.25f, 1f);
            var camo = new MantisCamouflage(extreme, Build(SpeciesId.PrayingMantis, "ma_lichen_shell"));
            camo.Tick(5f, 0f, true, false);
            Assert.AreEqual(AccountProgressionService.MinStatMultiplier, camo.Visibility, 1e-6f);
        }

        [Test]
        public void FullCamouflageFeedsTheGrabAmbushWindUp()
        {
            MantisCamouflage camo = Camo(DefaultMantis);
            MantisGrab grab = GrabWith(DefaultMantis);
            Hold(camo, 3f);
            Assert.IsTrue(grab.TryBegin(camo.IsFullyCamouflaged));
            camo.Tick(0.01f, 0f, false, grab.IsBusy);
            Assert.AreEqual(0f, camo.Level, "Starting the wind-up breaks cover.");
            grab.Tick(0.17f);
            Assert.AreEqual(MantisGrabPhase.WindUp, grab.Phase);
            Assert.IsTrue(grab.Tick(0.01f).ResolveDue);
        }
    }
}
