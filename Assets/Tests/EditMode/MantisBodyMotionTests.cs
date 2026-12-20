using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;
using static DragonflyHunter.Tests.EditMode.MantisTestSupport;

namespace DragonflyHunter.Tests.EditMode
{
    public class MantisBodyMotionTests
    {
        private const float Step = 0.02f;

        private static MantisLocomotion Walker(PartBuild build = null) => new MantisLocomotion(Tuning.Move, build ?? DefaultMantis);

        private static MantisIntent Push(float x, float y, float yaw = 0f, bool hop = false, bool glide = false) =>
            new MantisIntent(new Vector2(x, y), yaw, hop, glide);

        [Test]
        public void WalkingForwardAtZeroYawMovesAlongPlusZAtWalkSpeed()
        {
            MantisLocomotion walk = Walker();
            MantisIntent intent = Push(0f, 1f);
            walk.Tick(Step, intent.MoveMagnitude, false, false, true);
            Vector3 v = MantisBodyMotion.Velocity(walk, intent, false);
            Assert.AreEqual(MantisMoveState.Walking, walk.State);
            Assert.AreEqual(0f, v.x, 1e-4f);
            Assert.AreEqual(Tuning.Move.WalkSpeed, v.z, 1e-4f);
            Assert.AreEqual(-MantisBodyMotion.GroundStick, v.y, 1e-4f, "A walker hugs the ground.");
        }

        [Test]
        public void TheStickFollowsTheFacing()
        {
            MantisLocomotion walk = Walker();
            MantisIntent east = Push(0f, 1f, 90f);
            walk.Tick(Step, 1f, false, false, true);
            Vector3 forward = MantisBodyMotion.Velocity(walk, east, false);
            Assert.AreEqual(Tuning.Move.WalkSpeed, forward.x, 1e-4f);
            Assert.AreEqual(0f, forward.z, 1e-4f);

            Vector3 right = MantisBodyMotion.Velocity(walk, Push(1f, 0f), false);
            Assert.AreEqual(Tuning.Move.WalkSpeed, right.x, 1e-4f, "Strafing right at yaw 0 is +x.");
            Assert.AreEqual(0f, right.z, 1e-4f);
        }

        [Test]
        public void AStrikeOrAHoldRootsTheMantisButItStillFalls()
        {
            MantisLocomotion walk = Walker();
            walk.Tick(Step, 1f, false, false, true);
            Vector3 rooted = MantisBodyMotion.Velocity(walk, Push(0f, 1f), true);
            Assert.AreEqual(0f, rooted.x, 1e-6f);
            Assert.AreEqual(0f, rooted.z, 1e-6f);

            walk.Tick(Step, 0f, false, false, false);
            walk.Tick(Step, 0f, false, false, false);
            Assert.AreEqual(MantisMoveState.Falling, walk.State);
            Vector3 falling = MantisBodyMotion.Velocity(walk, Push(0f, 1f), true);
            Assert.Less(falling.y, 0f, "Rooting never holds a mantis up in the air.");
            Assert.AreEqual(Tuning.Move.WalkSpeed, falling.z, 1e-4f, "Air control keeps the ground speed it walked off with.");
        }

        [Test]
        public void AHopRisesAtTheHopImpulseAndCarriesHopSpeed()
        {
            MantisLocomotion walk = Walker();
            MantisIntent hop = Push(0f, 1f, 0f, true);
            walk.Tick(Step, hop.MoveMagnitude, hop.HopPressed, false, true);
            Vector3 v = MantisBodyMotion.Velocity(walk, hop, false);
            Assert.AreEqual(MantisMoveState.Hopping, walk.State);
            Assert.AreEqual(Tuning.Move.HopImpulse, v.y, 1e-4f);
            Assert.AreEqual(Tuning.Move.HopForwardSpeed, v.z, 1e-4f);
        }

        [Test]
        public void AHopNeverClimbsPastItsAirTimeCap()
        {
            MantisLocomotion walk = Walker();
            walk.Tick(Step, 0f, true, false, true);
            float height = 0f;
            float peak = 0f;
            for (int i = 0; i < 200; i++)
            {
                walk.Tick(Step, 0f, false, false, false);
                float vy = MantisBodyMotion.Velocity(walk, Push(0f, 0f), false).y;
                if (walk.AirTime > Tuning.Move.HopAirTimeCap) Assert.LessOrEqual(vy, 0f);
                height += vy * Step;
                if (height > peak) peak = height;
            }
            float physicsPeak = Tuning.Move.HopImpulse * Tuning.Move.HopImpulse / (2f * Tuning.Move.Gravity);
            Assert.LessOrEqual(peak, physicsPeak + 0.05f);
        }

        [Test]
        public void HoldingGlideOnTheDefaultBodySinksLikeAFallNotAGlide()
        {
            MantisLocomotion walk = Walker();
            walk.Tick(Step, 0f, true, false, true);
            for (int i = 0; i < 60; i++) walk.Tick(Step, 0f, false, true, false);
            Assert.IsFalse(walk.CanGlide, "Folded wings cannot glide.");
            Assert.AreNotEqual(MantisMoveState.Gliding, walk.State);
        }

        [Test]
        public void GlidingWingsSinkSlowlyAndNeverRise()
        {
            PartBuild gliding = Build(SpeciesId.PrayingMantis, "ma_gliding_wings");
            MantisLocomotion walk = Walker(gliding);
            Assert.IsTrue(walk.CanGlide);
            walk.Tick(Step, 0f, true, true, true);
            bool glided = false;
            for (int i = 0; i < 150; i++)
            {
                walk.Tick(Step, 1f, false, true, false);
                Vector3 v = MantisBodyMotion.Velocity(walk, Push(0f, 1f, 0f, false, true), false);
                if (walk.State != MantisMoveState.Gliding) continue;
                glided = true;
                Assert.AreEqual(-Tuning.Move.GlideSinkRate, v.y, 1e-4f);
            }
            Assert.IsTrue(glided);
        }

        [Test]
        public void TurningIsCappedPerStepAndTakesTheShortWayRound()
        {
            Assert.AreEqual(10f, MantisBodyMotion.TurnToward(0f, 90f, 10f), 1e-4f);
            Assert.AreEqual(350f, MantisBodyMotion.TurnToward(0f, 270f, 10f), 1e-4f, "Left is shorter than three quarters right.");
            Assert.AreEqual(5f, MantisBodyMotion.TurnToward(355f, 5f, 30f), 1e-4f, "Wraps through 360.");
            Assert.AreEqual(40f, MantisBodyMotion.TurnToward(40f, float.NaN, 30f), 1e-6f);
            Assert.AreEqual(40f, MantisBodyMotion.TurnToward(40f, 90f, 0f), 1e-6f);
        }

        [Test]
        public void TheHoldPointIsInFrontOfTheForelegsAndStretchesWithReach()
        {
            Vector3 near = MantisBodyMotion.HoldPoint(new Vector3(1f, 0f, 2f), 0f, 1f);
            Assert.AreEqual(1f, near.x, 1e-4f);
            Assert.AreEqual(2f + MantisBodyMotion.HoldDistance, near.z, 1e-4f);
            Assert.AreEqual(MantisBodyMotion.HoldHeight, near.y, 1e-4f);

            Vector3 east = MantisBodyMotion.HoldPoint(Vector3.zero, 90f, 1.5f);
            Assert.AreEqual(MantisBodyMotion.HoldDistance * 1.5f, east.x, 1e-4f);
            Assert.AreEqual(0f, east.z, 1e-4f);

            Vector3 bad = MantisBodyMotion.HoldPoint(Vector3.zero, 0f, float.NaN);
            Assert.AreEqual(MantisBodyMotion.HoldDistance, bad.z, 1e-4f, "A bad reach falls back to the base reach.");
        }

        [Test]
        public void TheHostSanitizesAClientIntent()
        {
            MantisIntent hostile = new MantisIntent(new Vector2(30f, 40f), -90f, true, false).Sanitized();
            Assert.AreEqual(1f, hostile.Move.magnitude, 1e-4f, "A long stick is clamped, so a client cannot walk faster.");
            Assert.AreEqual(0.6f, hostile.Move.x, 1e-4f);
            Assert.AreEqual(270f, hostile.Yaw, 1e-4f);

            MantisIntent broken = new MantisIntent(new Vector2(float.NaN, float.PositiveInfinity), float.NaN, false, true).Sanitized();
            Assert.AreEqual(0f, broken.Move.magnitude, 1e-6f);
            Assert.AreEqual(0f, broken.Yaw, 1e-6f);
            Assert.IsTrue(broken.GlideHeld);
        }

        [Test]
        public void AHopPressIsSpentOnce()
        {
            MantisIntent hop = Push(0f, 1f, 45f, true, true);
            MantisIntent after = hop.WithoutHop();
            Assert.IsFalse(after.HopPressed);
            Assert.IsTrue(after.GlideHeld);
            Assert.AreEqual(45f, after.Yaw);
        }
    }
}
