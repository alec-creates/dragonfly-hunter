using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;
using static DragonflyHunter.Tests.EditMode.MantisTestSupport;

namespace DragonflyHunter.Tests.EditMode
{
    public class MantisGrabEscapeTests
    {
        private const float HumanMashStep = 0.125f;

        private static PartBuild RaptorialMantis => Build(SpeciesId.PrayingMantis, Raptorial);

        /// <summary>Mashes at 8 presses per second until the grab ends and returns how many presses it took.</summary>
        private static int MashAtHumanRate(MantisGrab grab)
        {
            int presses = 0;
            for (int i = 0; i < 16 && grab.IsHolding; i++)
            {
                if (grab.RegisterMash()) presses++;
                grab.Tick(HumanMashStep);
            }
            return presses;
        }

        [Test]
        public void MashingAtAHumanRateEscapesAOneSecondHold()
        {
            MantisGrab grab = Holding(RaptorialMantis);
            int presses = MashAtHumanRate(grab);
            Assert.AreEqual(MantisGrabRelease.MashEscape, grab.LastRelease);
            Assert.AreEqual(8, presses);
            Assert.AreEqual(MantisGrabPhase.Recovering, grab.Phase);
            Assert.AreEqual(1, grab.LastVictimId);
            Assert.AreEqual(-1, grab.VictimId);
        }

        [Test]
        public void MashingCannotEscapeTheDefaultHalfSecondHoldWithoutADash()
        {
            MantisGrab grab = Holding(DefaultMantis);
            MashAtHumanRate(grab);
            Assert.AreEqual(MantisGrabRelease.Expired, grab.LastRelease);
        }

        [Test]
        public void PressesCloserThanTheMinimumIntervalDoNotCount()
        {
            MantisGrab grab = Holding(RaptorialMantis);
            int counted = 0;
            for (int i = 0; i < 500; i++)
                if (grab.RegisterMash()) counted++;
            Assert.AreEqual(1, counted, "Spam inside one tick counts once.");
            Assert.IsTrue(grab.IsHolding);
            Assert.AreEqual(Tuning.Grab.MashProgressPerPress, grab.EscapeProgress, 1e-5f);
        }

        [Test]
        public void SpammingEveryTickCannotBeatTheCap()
        {
            MantisGrab grab = Holding(RaptorialMantis);
            float elapsed = 0f;
            while (grab.IsHolding && elapsed < 2f)
            {
                grab.RegisterMash();
                grab.Tick(0.01f);
                elapsed += 0.01f;
            }
            Assert.GreaterOrEqual(elapsed, 0.7f, "Eight counted presses need at least seven min-intervals.");
        }

        [Test, Category("Smoke")]
        public void ADashAlwaysFreesTheVictim()
        {
            foreach (PartBuild build in new[] { DefaultMantis, RaptorialMantis })
            {
                MantisGrab grab = Holding(build);
                Assert.IsTrue(grab.RegisterDash());
                Assert.AreEqual(MantisGrabRelease.DashEscape, grab.LastRelease);
                Assert.IsFalse(grab.IsHolding);
            }
        }

        [Test]
        public void InputsOutsideAHoldDoNothing()
        {
            MantisGrab grab = GrabWith(DefaultMantis);
            Assert.IsFalse(grab.RegisterMash());
            Assert.IsFalse(grab.RegisterDash());
            Assert.IsFalse(grab.BreakByDust());
            Assert.IsFalse(grab.NotifyMantisHit());
            Assert.IsFalse(grab.Cancel());
            Assert.AreEqual(MantisGrabRelease.None, grab.LastRelease);
        }

        [Test]
        public void DustFromAnotherBugBreaksTheGrabAtOnce()
        {
            MantisGrab grab = Holding(RaptorialMantis);
            var cloud = new DustCloud(Vector3.zero, 3.5f, 2.5f, 1, 0);
            Assert.IsTrue(MantisGrab.DustReaches(cloud, new Vector3(1f, 0f, 0f), 4, 0));
            Assert.IsTrue(grab.BreakByDust());
            Assert.AreEqual(MantisGrabRelease.DustBurst, grab.LastRelease);
            Assert.IsFalse(grab.IsHolding);
        }

        [Test]
        public void DustThatDoesNotReachTheMantisIsIgnored()
        {
            var cloud = new DustCloud(Vector3.zero, 3.5f, 2.5f, 1, 0);
            Assert.IsFalse(MantisGrab.DustReaches(cloud, new Vector3(9f, 0f, 0f), 4, 0), "Outside the radius.");
            Assert.IsFalse(MantisGrab.DustReaches(cloud, Vector3.zero, 1, 0), "The cloud's own owner.");
            Assert.IsFalse(MantisGrab.DustReaches(new DustCloud(Vector3.zero, 3f, 2f, 1, 7), Vector3.zero, 4, 7), "Same family.");
            Assert.IsFalse(MantisGrab.DustReaches(null, Vector3.zero, 4, 0));
            cloud.Tick(5f);
            Assert.IsFalse(MantisGrab.DustReaches(cloud, Vector3.zero, 4, 0), "A settled cloud.");
        }

        [Test]
        public void OnlyGrabBreaksOnHitForelegsLoseTheGrabToADamagingHit()
        {
            MantisGrab raptorial = Holding(RaptorialMantis);
            Assert.IsTrue(raptorial.NotifyMantisHit());
            Assert.AreEqual(MantisGrabRelease.MantisHit, raptorial.LastRelease);

            MantisGrab grasping = Holding(DefaultMantis);
            Assert.IsFalse(grasping.NotifyMantisHit());
            Assert.IsTrue(grasping.IsHolding);
        }

        [Test]
        public void ARaptorialHolderHitByTheRealStrikeRulesLosesItsGrab()
        {
            MantisGrab grab = Holding(RaptorialMantis);
            PvpCombatConfig arena = MantisArenaRules.Apply(PvpFixtures.Config, Tuning);
            BugStrikeResult hit = PvpStrikeRules.Resolve(PvpFixtures.Dragonfly(1), PvpFixtures.Mantis(4), 1f, 1f, arena);
            Assert.AreEqual(StrikeOutcome.Hit, hit.Outcome);
            grab.NotifyMantisHit();
            Assert.IsFalse(grab.IsHolding);
        }

        [Test]
        public void ExpiredHoldReleasesNormallyAndCoolsDown()
        {
            MantisGrab grab = Holding(DefaultMantis);
            MantisGrabTick last = default;
            int guard = 0;
            while (grab.IsHolding && guard++ < 100) last = grab.Tick(0.05f);
            Assert.IsTrue(last.Released);
            Assert.AreEqual(MantisGrabRelease.Expired, last.ReleaseReason);
            Assert.AreEqual(MantisGrabPhase.Recovering, grab.Phase);
            Assert.IsFalse(grab.TryBegin(false));
            grab.Tick(Tuning.Grab.ReleaseRecoverySeconds + 0.01f);
            Assert.AreEqual(MantisGrabPhase.Ready, grab.Phase);
            Assert.IsFalse(grab.IsRegrabImmune(1), "A natural release gives no immunity.");
        }

        [Test]
        public void AnEscapedVictimCannotBeGrabbedAgainForAMoment()
        {
            MantisGrab grab = Holding(RaptorialMantis);
            grab.RegisterDash();
            Assert.IsTrue(grab.IsRegrabImmune(1));
            Assert.IsFalse(grab.IsRegrabImmune(2));

            grab.Tick(0.9f);
            WindUp(grab);
            MantisGrabResult immune = grab.Resolve(PvpFixtures.Mantis(4), PvpFixtures.Dragonfly(1), 1.5f, PvpFixtures.Config);
            Assert.AreEqual(MantisGrabMiss.RegrabImmune, immune.Miss);

            grab.Tick(3f);
            Assert.IsFalse(grab.IsRegrabImmune(1));
            WindUp(grab);
            Assert.IsTrue(grab.Resolve(PvpFixtures.Mantis(4), PvpFixtures.Dragonfly(1), 1.5f, PvpFixtures.Config).Connected);
        }

        // Regression: a mantis holding prey when a bird called was stuck until the hold ran out.
        [Test]
        public void TheMantisCanLetGoOfAHoldButNotByHammeringTheGrab()
        {
            MantisGrab grab = GrabWith(DefaultMantis);
            Assert.IsTrue(grab.TryBegin(false));
            Assert.IsFalse(grab.LetGo(), "Nothing is held during the wind-up.");
            Assert.AreEqual(MantisGrabPhase.WindUp, grab.Phase);

            foreach (bool byGrabPress in new[] { false, true })
            {
                grab = Holding(DefaultMantis);
                grab.Tick(MantisGrab.LetGoGuardSeconds + 0.01f);
                Assert.IsTrue(byGrabPress ? grab.LetGoByGrabPress() : grab.LetGo());
                Assert.IsFalse(grab.IsBusy, "Free to move at once.");
                Assert.AreEqual(MantisGrabRelease.Expired, grab.LastRelease);
                Assert.AreEqual(-1, grab.VictimId);
                Assert.AreEqual(0f, grab.Tick(0.05f).Damage);
            }

            grab = GrabWith(DefaultMantis);
            Assert.IsTrue(grab.TryBegin(false));
            Assert.IsFalse(grab.TryBegin(false), "A second press in the wind-up.");
            while (grab.Phase == MantisGrabPhase.WindUp) grab.Tick(0.05f);
            Assert.IsTrue(grab.Resolve(PvpFixtures.Mantis(4), PvpFixtures.Dragonfly(1), 1.5f, PvpFixtures.Config).Connected);
            grab.Tick(MantisGrab.LetGoGuardSeconds + 0.01f);
            Assert.IsFalse(grab.LetGoByGrabPress());
            Assert.IsTrue(grab.IsHolding, "Hammering the grab never drops the prey.");
            Assert.IsTrue(grab.LetGo(), "A pounce still does.");

            // Presses 0.40 s apart: the second lands 0.05 s into the hold, with none in the wind-up.
            grab = Holding(DefaultMantis);
            grab.Tick(0.05f);
            Assert.IsFalse(grab.LetGo(), "A pounce pressed at the wind-up keeps the prey too.");
            Assert.IsFalse(grab.LetGoByGrabPress(), "Pressed at the wind-up, not at the hold.");
            grab.Tick(MantisGrab.LetGoGuardSeconds);
            Assert.IsFalse(grab.LetGoByGrabPress(), "Still hammering.");
            Assert.IsTrue(grab.IsHolding);

            grab.RegisterMash();
            Assert.IsTrue(grab.LetGo());
            Assert.IsTrue(grab.IsRegrabImmune(1), "It was already breaking free.");
        }

        [Test]
        public void CancelEndsTheHold()
        {
            MantisGrab grab = Holding(DefaultMantis);
            Assert.IsTrue(grab.Cancel());
            Assert.AreEqual(MantisGrabRelease.Cancelled, grab.LastRelease);
        }

        [Test]
        public void CancelDuringWindUpNeverLeavesTheGrabStuck()
        {
            MantisGrab grab = GrabWith(DefaultMantis);
            Assert.IsTrue(grab.TryBegin(false));
            Assert.AreEqual(MantisGrabPhase.WindUp, grab.Phase);
            Assert.IsTrue(grab.Cancel());
            Assert.AreNotEqual(MantisGrabPhase.WindUp, grab.Phase);
            Assert.AreNotEqual(MantisGrabPhase.Resolving, grab.Phase);
            Assert.IsFalse(grab.IsHolding);
        }
    }
}
