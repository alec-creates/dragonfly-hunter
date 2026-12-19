using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class WornBugAnimatorTests
    {
        private const float Frame = 1f / 60f;

        /// <summary>A dragonfly with a mirrored wing pair, two mirrored leg pairs and one eye on the midline.</summary>
        private static CreatureBlueprint Bug()
        {
            CreatureBlueprint b = CreatureTemplate.Create(SpeciesId.Dragonfly);
            Assert.IsTrue(b.AddAttachment(new PartAttachment("df_clear_wings", 0.6f, 75f, true)));
            Assert.IsTrue(b.AddAttachment(new PartAttachment("df_basket_legs", 0.72f, 120f, true)));
            Assert.IsTrue(b.AddAttachment(new PartAttachment("df_basket_legs", 0.55f, 120f, true)));
            Assert.IsTrue(b.AddAttachment(new PartAttachment("df_compound_eyes", 0.95f, 0f, false)));
            return b;
        }

        private static int Find(WornBugAnimator a, PartSlot slot, bool mirror, int skip = 0)
        {
            for (int i = 0; i < a.PartCount; i++)
                if (a.Slot(i) == slot && a.IsMirrorCopy(i) == mirror && skip-- == 0) return i;
            Assert.Fail("no " + slot);
            return -1;
        }

        private static void Run(WornBugAnimator a, float seconds, float speed, bool airborne)
        {
            for (float t = 0f; t < seconds; t += Frame) a.Tick(Frame, speed, airborne);
        }

        [Test]
        public void ReadsTheBlueprintsPlacedPartsAndRanksLegsFrontToBack()
        {
            var a = new WornBugAnimator(Bug());
            Assert.AreEqual(7, a.PartCount);
            int front = Find(a, PartSlot.Forelegs, false);
            int back = Find(a, PartSlot.Forelegs, false, 1);
            Assert.AreEqual(0, a.LegRank(front));
            Assert.AreEqual(1, a.LegRank(back));
            Assert.AreEqual(-1, a.LegRank(Find(a, PartSlot.Wings, false)));
            Assert.IsFalse(a.IsLeg(Find(a, PartSlot.Eyes, false)));
        }

        [Test]
        public void ClipFollowsFlightAndGroundSpeed()
        {
            Assert.AreEqual(CreatureAnimationClip.Fly, WornBugAnimator.ChooseClip(true, 0f));
            Assert.AreEqual(CreatureAnimationClip.Walk, WornBugAnimator.ChooseClip(false, 0.5f));
            Assert.AreEqual(CreatureAnimationClip.Idle, WornBugAnimator.ChooseClip(false, 0.05f));

            Assert.IsTrue(WornBugAnimator.IsAirborne(false, false, 0f), "off the ground is flight for anyone");
            Assert.IsTrue(WornBugAnimator.IsAirborne(true, true, 3f), "a flyer skimming the ground still flies");
            Assert.IsFalse(WornBugAnimator.IsAirborne(true, true, 0.1f), "a flyer that stopped on the ground has landed");
            Assert.IsFalse(WornBugAnimator.IsAirborne(false, true, 3f), "a walker on the ground walks");
        }

        [Test]
        public void FlyingFlapsTheWingsInMirrorAndFasterAtSpeed()
        {
            var a = new WornBugAnimator(Bug());
            Run(a, 1f, 2f, true);
            Assert.AreEqual(CreatureAnimationClip.Fly, a.Clip);
            Assert.AreEqual(1f, a.Blend);

            int wing = Find(a, PartSlot.Wings, false);
            int twin = Find(a, PartSlot.Wings, true);
            float lowest = float.MaxValue, highest = float.MinValue;
            for (int f = 0; f < 30; f++)
            {
                a.Tick(Frame, 2f, true);
                CreaturePoseOffset left = a.PartOffset(wing);
                CreaturePoseOffset right = a.PartOffset(twin);
                Assert.AreEqual(left.Euler.z, -right.Euler.z, 1e-4f, "the pair beats as mirror images");
                Assert.LessOrEqual(Mathf.Abs(left.Euler.z), CreatureAnimationPose.MaxPartAngle);
                lowest = Mathf.Min(lowest, left.Euler.z);
                highest = Mathf.Max(highest, left.Euler.z);
                Pose pose = a.PartPose(wing, 1f);
                Assert.AreNotEqual(a.RestPose(wing).rotation, pose.rotation);
            }
            Assert.Greater(highest - lowest, 60f, "a full wingbeat in half a second");

            Assert.Greater(WornBugAnimator.PlaybackRate(CreatureAnimationClip.Fly, WornBugAnimator.ReferenceFlightSpeed),
                WornBugAnimator.PlaybackRate(CreatureAnimationClip.Fly, 0f));
            var slow = new WornBugAnimator(Bug());
            var fast = new WornBugAnimator(Bug());
            Run(slow, 1f, 0f, true);
            Run(fast, 1f, 12f, true);
            Assert.Greater(fast.ClipTime, slow.ClipTime * 1.3f, "wings beat faster in fast flight");
        }

        [Test]
        public void FlyingTucksTheLegsAndKeepsTheBodyWhereFlightPutsIt()
        {
            var a = new WornBugAnimator(Bug());
            Run(a, 1f, 4f, true);
            Assert.AreEqual(1f, a.AirWeight);
            Assert.AreEqual(1.5f - WornBugAnimator.TuckDrop * 0.2f, a.LegFloor(1.5f, 0f, 0.2f), 1e-5f);
            Assert.Less(Mathf.Abs(a.BodyOffset.Position.y), 0.1f, "no plinth hover lift in play");
            int leg = Find(a, PartSlot.Forelegs, false);
            Assert.AreEqual(0f, a.Foot(leg).Forward);
            Assert.AreEqual(0f, a.Foot(leg).Lift);
        }

        [Test]
        public void WalkingStepsTheLegsInATripodAndFollowsTheSpeed()
        {
            var a = new WornBugAnimator(Bug());
            Run(a, 1f, 0.8f, false);
            Assert.AreEqual(CreatureAnimationClip.Walk, a.Clip);
            Assert.AreEqual(0f, a.AirWeight);
            Assert.AreEqual(0.2f, a.LegFloor(1.5f, 0.2f, 0.3f), 1e-5f, "grounded legs reach the plinth floor");

            int frontLeft = Find(a, PartSlot.Forelegs, false);
            int frontRight = Find(a, PartSlot.Forelegs, true);
            int backLeft = Find(a, PartSlot.Forelegs, false, 1);
            float minForward = float.MaxValue, maxForward = float.MinValue;
            for (int f = 0; f < 90; f++)
            {
                a.Tick(Frame, 0.8f, false);
                CreatureFootStep fl = a.Foot(frontLeft);
                CreatureFootStep fr = a.Foot(frontRight);
                CreatureFootStep bl = a.Foot(backLeft);
                Assert.AreNotEqual(fl.Swinging, fr.Swinging, "twins step half a cycle apart");
                Assert.AreNotEqual(fl.Swinging, bl.Swinging, "neighbouring pairs on one side alternate");
                minForward = Mathf.Min(minForward, fl.Forward);
                maxForward = Mathf.Max(maxForward, fl.Forward);
            }
            Assert.Greater(maxForward - minForward, CreatureWalkGait.StrideLength * 0.8f, "each foot strides");

            Assert.AreEqual(WornBugAnimator.MinWalkRate, WornBugAnimator.PlaybackRate(CreatureAnimationClip.Walk, 0.01f));
            Assert.AreEqual(2f, WornBugAnimator.PlaybackRate(CreatureAnimationClip.Walk, WornBugAnimator.ReferenceWalkSpeed * 2f), 1e-5f);
            Assert.AreEqual(WornBugAnimator.MaxWalkRate, WornBugAnimator.PlaybackRate(CreatureAnimationClip.Walk, 50f));
        }

        [Test]
        public void StandingStillPlantsTheFeetAndBobsGently()
        {
            var a = new WornBugAnimator(Bug());
            int leg = Find(a, PartSlot.Forelegs, false);
            float lowest = float.MaxValue, highest = float.MinValue;
            for (int f = 0; f < 180; f++)
            {
                a.Tick(Frame, 0f, false);
                Assert.AreEqual(CreatureAnimationClip.Idle, a.Clip);
                Assert.AreEqual(0f, a.Foot(leg).Lift);
                float y = a.BodyOffset.Position.y;
                lowest = Mathf.Min(lowest, y);
                highest = Mathf.Max(highest, y);
            }
            Assert.Greater(highest - lowest, 0.01f, "the body breathes");
            Assert.Less(highest - lowest, 0.1f, "but only subtly");
        }

        [Test]
        public void ClipChangesCrossFade()
        {
            var a = new WornBugAnimator(Bug());
            Run(a, 0.5f, 0f, false);
            int wing = Find(a, PartSlot.Wings, false);
            int leg = Find(a, PartSlot.Forelegs, false);

            a.Tick(Frame, 0f, true);
            Assert.AreEqual(CreatureAnimationClip.Fly, a.Clip);
            Assert.Less(a.Blend, 0.2f);
            Assert.Greater(a.AirWeight, 0f);
            Assert.Less(a.AirWeight, 1f, "legs tuck gradually");
            Assert.Less(Mathf.Abs(a.PartOffset(wing).Euler.z), 15f, "no snap into a full wingbeat");

            Run(a, WornBugAnimator.BlendSeconds, 0f, true);
            Assert.AreEqual(1f, a.Blend);
            Assert.AreEqual(1f, a.AirWeight);

            // Landing and walking off fades the gait in from planted feet.
            a.Tick(Frame, 0.8f, false);
            a.Tick(Frame, 0.8f, false);
            Assert.AreEqual(CreatureAnimationClip.Walk, a.Clip);
            Assert.Less(Mathf.Abs(a.Foot(leg).Forward), CreatureWalkGait.StrideLength * 0.5f * 0.3f);
        }

        [Test]
        public void SpeedIsSmoothedAndBadInputIsIgnored()
        {
            var a = new WornBugAnimator(Bug());
            a.Tick(Frame, 10f, false);
            Assert.Less(a.Speed, 10f * 0.2f, "one jittery frame does not jump the pace");
            a.Tick(float.NaN, float.PositiveInfinity, false);
            Assert.IsFalse(float.IsNaN(a.Speed) || float.IsInfinity(a.Speed));
            Assert.IsFalse(float.IsNaN(a.ClipTime));

            var empty = new WornBugAnimator(CreatureTemplate.Create(SpeciesId.Moth));
            Assert.AreEqual(0, empty.PartCount);
            empty.Tick(Frame, 1f, true);
            Assert.AreEqual(CreatureAnimationClip.Fly, empty.Clip);
        }
    }
}
