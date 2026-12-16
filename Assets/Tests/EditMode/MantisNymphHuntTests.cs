using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class MantisNymphHuntTests
    {
        private static readonly MantisNymphTuning T = MantisNymphTuning.Default;

        /// <summary>Holds still long enough for a full camouflage charge.</summary>
        private static void Settle(MantisNymphHunt hunt, bool inReeds)
        {
            for (int i = 0; i < 40; i++) hunt.Tick(0.1f, 0f, inReeds);
        }

        [Test]
        public void HoldingStillFillsTheCamouflageAndMovingDrainsIt()
        {
            var hunt = new MantisNymphHunt();
            Assert.IsFalse(hunt.IsHidden);
            Settle(hunt, true);
            Assert.IsTrue(hunt.IsHidden);
            Assert.AreEqual(1f, hunt.Camouflage, 1e-5f);

            for (int i = 0; i < 5; i++) hunt.Tick(0.1f, 1.5f, true);
            Assert.IsFalse(hunt.IsHidden);
            Assert.Less(hunt.Camouflage, 1f);
        }

        [Test]
        public void ItUsesTheAdultsStillnessClock()
        {
            var hunt = new MantisNymphHunt();
            Assert.AreEqual(MantisCamouflageTuning.Default.SecondsToFill, hunt.Stillness.Tuning.SecondsToFill, 1e-5f);
            Assert.AreEqual(MantisCamouflageTuning.Default.StillSpeed, hunt.Stillness.Tuning.StillSpeed, 1e-5f);
        }

        [Test]
        public void TheReedsAndStillnessHideItFromPrey()
        {
            var hunt = new MantisNymphHunt();
            hunt.Tick(0.1f, 1.5f, false);
            float open = hunt.NoticeRange(1f);
            Assert.AreEqual(T.PreyNoticeRange, open, 1e-4f, "A moving nymph in the open is seen at the full range.");

            hunt.Tick(0.1f, 1.5f, true);
            float reeds = hunt.NoticeRange(1f);
            Assert.Less(reeds, open);

            Settle(hunt, true);
            float frozen = hunt.NoticeRange(1f);
            Assert.Less(frozen, reeds);
            Assert.GreaterOrEqual(frozen, T.PreyNoticeRange * BugVisibility.Floor - 1e-4f, "Nothing hides below the floor.");
        }

        [Test]
        public void AFrozenNymphInTheReedsReachesPreyBeforeItIsNoticed()
        {
            // Prey only scatters inside the notice range, so the ambush grab must reach past it or nothing is ever caught.
            var hunt = new MantisNymphHunt();
            Settle(hunt, true);
            Assert.IsTrue(hunt.IsHidden);
            float notice = hunt.NoticeRange(1f);
            Assert.IsTrue(hunt.TryStartGrab());
            Assert.Greater(hunt.GrabReach, notice);
        }

        [Test]
        public void AMovingNymphIsNoticedBeforeItIsInReach()
        {
            var hunt = new MantisNymphHunt();
            hunt.Tick(0.1f, 1.5f, true);
            Assert.Greater(hunt.NoticeRange(1f), T.Reach * T.AmbushReachScale);
        }

        [Test]
        public void RainHidesItToo()
        {
            var hunt = new MantisNymphHunt();
            hunt.Tick(0.1f, 1.5f, false);
            Assert.Less(hunt.NoticeRange(0.7f), hunt.NoticeRange(1f));
        }

        [Test]
        public void AGrabFromFullCamouflageIsAnAmbush()
        {
            var hunt = new MantisNymphHunt();
            Settle(hunt, true);
            Assert.IsTrue(hunt.TryStartGrab());
            Assert.IsTrue(hunt.GrabIsAmbush);
            Assert.AreEqual(T.Reach * T.AmbushReachScale, hunt.GrabReach, 1e-5f);
            Assert.AreEqual(T.AmbushBonusEp, hunt.BonusEp);
        }

        [Test]
        public void AGrabInTheOpenIsPlainAndPaysNoBonus()
        {
            var hunt = new MantisNymphHunt();
            Assert.IsTrue(hunt.TryStartGrab());
            Assert.IsFalse(hunt.GrabIsAmbush);
            Assert.AreEqual(T.Reach, hunt.GrabReach, 1e-5f);
            Assert.AreEqual(0, hunt.BonusEp);
        }

        [Test]
        public void TheSpeciesReachStatScalesTheGrab()
        {
            var hunt = new MantisNymphHunt();
            hunt.TryStartGrab(1.16f);
            Assert.AreEqual(T.Reach * 1.16f, hunt.GrabReach, 1e-5f);
        }

        [Test]
        public void GrabbingBreaksCover()
        {
            var hunt = new MantisNymphHunt();
            Settle(hunt, true);
            hunt.TryStartGrab();
            Assert.AreEqual(0f, hunt.Camouflage, 1e-5f);
            hunt.Tick(0.05f, 0f, true);
            Assert.AreEqual(0f, hunt.Camouflage, 1e-5f, "The wind-up still counts as attacking.");
        }

        [Test]
        public void TheForelegsCloseAfterTheWindUpOnce()
        {
            var hunt = new MantisNymphHunt();
            hunt.TryStartGrab();
            Assert.IsTrue(hunt.IsGrabbing);
            Assert.IsFalse(hunt.Tick(T.WindUpSeconds * 0.5f, 0f, false));
            Assert.IsTrue(hunt.Tick(T.WindUpSeconds, 0f, false));
            Assert.IsFalse(hunt.IsGrabbing);
            Assert.IsFalse(hunt.Tick(0.1f, 0f, false), "One snap per grab.");
        }

        [Test]
        public void TheCooldownBlocksTheNextGrabAndAnAmbushRecoversFaster()
        {
            var plain = new MantisNymphHunt();
            plain.TryStartGrab();
            plain.Tick(T.WindUpSeconds + 0.01f, 0f, false);
            Assert.IsFalse(plain.TryStartGrab());
            plain.Tick(T.CooldownSeconds, 0f, false);
            Assert.IsTrue(plain.TryStartGrab());

            var ambush = new MantisNymphHunt();
            Settle(ambush, true);
            ambush.TryStartGrab();
            ambush.Tick(T.CooldownSeconds * T.AmbushCooldownScale + 0.01f, 0f, true);
            Assert.IsTrue(ambush.CanGrab);
        }

        [Test]
        public void TheGrabTakesPreyAheadInReachOnly()
        {
            var hunt = new MantisNymphHunt();
            hunt.TryStartGrab();
            Vector3 forward = Vector3.forward;
            Assert.IsTrue(hunt.InGrab(forward, new Vector3(0f, 0.3f, T.Reach * 0.9f)), "Height does not matter.");
            Assert.IsFalse(hunt.InGrab(forward, new Vector3(0f, 0f, T.Reach * 1.2f)), "Out of reach.");
            Assert.IsFalse(hunt.InGrab(forward, new Vector3(0f, 0f, -T.Reach * 0.5f)), "Behind the head.");
            Assert.IsFalse(hunt.InGrab(forward, new Vector3(T.Reach * 0.7f, 0f, 0.05f)), "Off to the side.");
            Assert.IsTrue(hunt.InGrab(forward, new Vector3(0.01f, 0f, 0.01f)), "Right under the head.");
        }

        [Test]
        public void AGrownNymphMoltsOnlyInTheReedsAndNotMidGrab()
        {
            var hunt = new MantisNymphHunt();
            hunt.Tick(0.1f, 0f, false);
            Assert.IsFalse(hunt.CanMolt(true), "Out of the reeds.");
            hunt.Tick(0.1f, 0f, true);
            Assert.IsFalse(hunt.CanMolt(false), "Not grown.");
            Assert.IsTrue(hunt.CanMolt(true));
            hunt.TryStartGrab();
            Assert.IsFalse(hunt.CanMolt(true), "Mid-grab.");
        }

        [Test]
        public void ResetStartsANewLifeSeenAndReady()
        {
            var hunt = new MantisNymphHunt();
            Settle(hunt, true);
            hunt.TryStartGrab();
            hunt.Reset();
            Assert.IsFalse(hunt.IsGrabbing);
            Assert.IsTrue(hunt.CanGrab);
            Assert.AreEqual(0f, hunt.Camouflage);
            Assert.IsFalse(hunt.InReeds);
            Assert.AreEqual(1f, hunt.GrabReadiness);
        }

        [Test]
        public void BadTicksAndTuningAreIgnored()
        {
            var hunt = new MantisNymphHunt();
            Assert.IsFalse(hunt.Tick(float.NaN, 0f, true));
            Assert.IsFalse(hunt.Tick(-1f, 0f, true));
            Assert.AreEqual(0f, hunt.Camouflage);

            var odd = new MantisNymphTuning(float.NaN, -1f, float.NaN, 5f, 0.5f, 2f, -3, float.NaN, -2f, MantisCamouflageTuning.Default);
            Assert.AreEqual(0f, odd.WindUpSeconds);
            Assert.AreEqual(0f, odd.CooldownSeconds);
            Assert.Greater(odd.Reach, 0f);
            Assert.AreEqual(1f, odd.ConeDot);
            Assert.AreEqual(1f, odd.AmbushReachScale);
            Assert.AreEqual(1f, odd.AmbushCooldownScale);
            Assert.AreEqual(0, odd.AmbushBonusEp);
            Assert.AreEqual(0f, odd.PreyNoticeRange);

            var instant = new MantisNymphHunt(odd);
            Assert.IsTrue(instant.TryStartGrab());
            Assert.IsTrue(instant.Tick(0.01f, 0f, false), "A zero wind-up closes on the next tick.");
        }
    }
}
