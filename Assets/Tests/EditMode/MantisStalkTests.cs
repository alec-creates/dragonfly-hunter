using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;
using static DragonflyHunter.Tests.EditMode.MantisTestSupport;

namespace DragonflyHunter.Tests.EditMode
{
    /// <summary>The mantis as an ambush predator: the stalk, the reeds that hide it, and the tells its victim can read.</summary>
    public class MantisStalkTests
    {
        private const float Step = 0.02f;

        private static MantisCamouflage Hidden()
        {
            var camo = new MantisCamouflage(Tuning.Camouflage, DefaultMantis);
            camo.Tick(3f, 0f, false, false);
            Assert.IsTrue(camo.IsFullyCamouflaged);
            return camo;
        }

        // ---------- Movement ----------

        [Test]
        public void AStalkIsAThirdOfTheWalkAndWinsOverTheSprint()
        {
            var body = new MantisLocomotion(Tuning.Move, DefaultMantis);
            body.Tick(Step, 1f, false, false, true, true, true);
            Assert.IsTrue(body.IsStalking);
            Assert.IsFalse(body.IsSprinting);
            Assert.AreEqual(1.8f, body.HorizontalSpeedCap, 1e-4f);
            Assert.AreEqual(Tuning.Move.WalkSpeed / 3f, body.HorizontalSpeedCap, 1e-3f);

            body.Tick(Step, 0f, false, false, true, false, true);
            Assert.IsFalse(body.IsStalking, "Crouched in place is stillness, not a stalk.");
            body.Tick(Step, 1f, false, false, true);
            Assert.AreEqual(Tuning.Move.WalkSpeed, body.HorizontalSpeedCap, 1e-5f, "Letting go walks again.");
        }

        [Test]
        public void TheStalkSpeedFallsBackToTheWalkAndNeverPassesIt()
        {
            MantisMoveTuning Move(float stalk) => new MantisMoveTuning(6f, 220f, 7f, 5.5f, 1.2f, 1f, 20f, 0.1f, 4.5f, 2f, 0f, stalk);
            Assert.AreEqual(2f, Move(0f).StalkSpeed, 1e-4f);
            Assert.AreEqual(2f, Move(float.NaN).StalkSpeed, 1e-4f);
            Assert.AreEqual(6f, Move(9f).StalkSpeed, 1e-4f);
        }

        [Test]
        public void TheShippedStalkIsSlowEnoughToKeepCover()
        {
            MantisSettings settings = Resources.Load<MantisSettings>(MantisSettings.ResourcePath);
            Assert.IsNotNull(settings);
            foreach (MantisTuning tuning in new[] { Tuning, settings.Tuning })
            {
                Assert.IsTrue(tuning.Camouflage.IsStalking(tuning.Move.StalkSpeed));
                Assert.IsFalse(tuning.Camouflage.IsStalking(tuning.Move.WalkSpeed));
            }
        }

        [Test]
        public void TheStalkSurvivesSanitizingAndSpendingTheHop()
        {
            var intent = new MantisIntent(Vector2.up, 0f, true, false, false, true);
            Assert.IsTrue(intent.Sanitized().StalkHeld);
            Assert.IsTrue(intent.WithoutHop().StalkHeld);
        }

        [Test]
        public void APounceBurstsAtFullSpeedHoweverGentlyTheStickIsPushed()
        {
            var body = new MantisLocomotion(Tuning.Move, DefaultMantis);
            body.Tick(Step, 0.3f, true, false, true, false, true);
            Vector3 v = MantisBodyMotion.Velocity(body, new MantisIntent(new Vector2(0.3f, 0f), 0f, false, false), false);
            Assert.AreEqual(Tuning.Move.HopForwardSpeed, v.x, 1e-3f);
            Assert.AreEqual(0f, v.z, 1e-3f);
        }

        // ---------- Camouflage ----------

        [Test]
        public void AStalkLosesCoverFiveTimesSlowerThanAWalk()
        {
            MantisCamouflage stalking = Hidden();
            stalking.Tick(1f, Tuning.Move.StalkSpeed, false, false);
            Assert.AreEqual(0.8f, stalking.Level, 1e-4f);
            Assert.IsFalse(stalking.IsFullyCamouflaged, "The ambush still wants a last moment of stillness.");

            MantisCamouflage walking = Hidden();
            walking.Tick(1f, Tuning.Move.WalkSpeed, false, false);
            Assert.AreEqual(0f, walking.Level, 1e-4f);
            Assert.Less(stalking.Visibility, walking.Visibility);
        }

        [Test, Category("Smoke")]
        public void AStalkNeverBuildsCoverAndAnAttackStillBreaksIt()
        {
            var seen = new MantisCamouflage(Tuning.Camouflage, DefaultMantis);
            seen.Tick(5f, Tuning.Move.StalkSpeed, false, false);
            Assert.AreEqual(0f, seen.Level);

            MantisCamouflage attacking = Hidden();
            attacking.Tick(0.01f, Tuning.Move.StalkSpeed, false, true);
            Assert.AreEqual(0f, attacking.Level);
        }

        [Test]
        public void TappingTheStickDoesNotKeepCoverToppedUp()
        {
            foreach (float speed in new[] { Tuning.Move.StalkSpeed, Tuning.Move.WalkSpeed })
            {
                MantisCamouflage tapping = Hidden();
                float last = tapping.Level;
                for (int tap = 0; tap < 4; tap++)
                {
                    for (int i = 0; i < 5; i++) tapping.Tick(Step, speed, false, false);
                    Assert.Less(tapping.Level, last, "Each tap costs cover at " + speed);
                    last = tapping.Level;
                    for (int i = 0; i < 10; i++) tapping.Tick(Step, 0f, false, false);
                    Assert.AreEqual(last, tapping.Level, 1e-6f, "0.2 s of rest wins none back.");
                }
            }
        }

        [Test]
        public void CoverBuildsAgainAfterAQuarterSecondOfRest()
        {
            MantisCamouflage camo = Hidden();
            camo.Tick(0.5f, Tuning.Move.WalkSpeed, false, false);
            Assert.AreEqual(0.5f, camo.Level, 1e-4f);
            camo.Tick(0.2f, 0f, false, false);
            Assert.AreEqual(0.5f, camo.Level, 1e-4f);
            camo.Tick(0.25f, 0f, false, false);
            Assert.AreEqual(0.6f, camo.Level, 1e-4f, "The last 0.2 s of the 0.45 count.");
            Assert.IsTrue(camo.IsStill);
        }

        [Test]
        public void AnUnreadableSpeedIsNotAStalk()
        {
            Assert.IsFalse(Tuning.Camouflage.IsStalking(float.NaN));
            Assert.IsFalse(Tuning.Camouflage.IsStalking(0f));
            Assert.AreEqual(0.5f, Tuning.Camouflage.CoverStep(0.5f, float.NaN), 1e-6f);
        }

        // ---------- The speed cover is judged by ----------

        [Test]
        public void SlopesAndWallsDoNotChangeHowAStalkOrAWalkIsJudged()
        {
            float stalk = Tuning.Move.StalkSpeed;
            foreach (float real in new[] { 0f, 0.6f, 2.25f })
            {
                float judged = MantisBodyMotion.CoverSpeed(false, stalk, new Vector3(0f, -1f, real));
                Assert.IsTrue(Tuning.Camouflage.IsStalking(judged), "Moving at " + real);
            }
            Assert.AreEqual(Tuning.Move.WalkSpeed, MantisBodyMotion.CoverSpeed(false, Tuning.Move.WalkSpeed, Vector3.zero), 1e-5f,
                "Walking into a wall is not holding still.");
        }

        [Test]
        public void AShoveOrAFlightIsJudgedByTheRealSpeed()
        {
            Assert.AreEqual(5f, MantisBodyMotion.CoverSpeed(false, 0f, new Vector3(3f, -9f, 4f)), 1e-4f, "Shoved: over the ground only.");
            Assert.AreEqual(0.8f, MantisBodyMotion.CoverSpeed(false, 0f, new Vector3(0.8f, 0f, 0f)), 1e-4f, "A nudge counts while standing.");
            Assert.AreEqual(0f, MantisBodyMotion.CoverSpeed(false, 0f, new Vector3(MantisBodyMotion.SettleSpeed * 0.5f, 0f, 0f)),
                "Settling on the worst slope (45 degrees) does not.");
            Assert.AreEqual(13f, MantisBodyMotion.CoverSpeed(true, 0f, new Vector3(3f, 12f, 4f)), 1e-4f, "In the air: all of it.");
        }

        [Test]
        public void AStandingMantisSettlesThenStopsPressingSoItCannotSlide()
        {
            var idle = new MantisIntent(Vector2.zero, 0f, false, false);
            var body = new MantisLocomotion(Tuning.Move, DefaultMantis);
            body.Tick(Step, 0f, false, false, true);
            Assert.AreEqual(-MantisBodyMotion.SettleSpeed, MantisBodyMotion.Velocity(body, idle, false).y, 1e-5f, "It settles first.");
            for (int i = 0; i < 10; i++) body.Tick(Step, 0f, false, false, true);
            Assert.AreEqual(Vector3.zero, MantisBodyMotion.Velocity(body, idle, false));
            Assert.AreEqual(Vector3.zero, MantisBodyMotion.Velocity(body, idle, true), "Rooted by a grab too.");

            body.Tick(Step, 1f, false, false, true);
            Assert.AreEqual(-MantisBodyMotion.GroundStick, MantisBodyMotion.Velocity(body, idle, false).y, 1e-5f, "Walking hugs the ground again.");
            for (int i = 0; i < 10; i++) body.Tick(Step, 0f, false, false, true);
            body.Tick(Step, 0f, false, false, false);
            Assert.AreEqual(0f, body.RestSeconds, "In the air it is not at rest, so it settles again on landing.");
        }

        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        public void APushTooLightToLeaveStillnessIsNoPush(bool sprint, bool stalk)
        {
            float speed = stalk ? Tuning.Move.StalkSpeed : sprint ? Tuning.Move.SprintSpeed : Tuning.Move.WalkSpeed;
            float still = Tuning.Camouflage.StillSpeed;
            var body = new MantisLocomotion(Tuning.Move, DefaultMantis);

            var light = new MantisIntent(new Vector2(0f, still * 0.98f / speed), 0f, false, false, sprint, stalk);
            for (int i = 0; i < 12; i++) body.Tick(Step, light.MoveMagnitude, false, false, true, sprint, stalk);
            Assert.AreEqual(MantisMoveState.Grounded, body.State);
            Assert.AreEqual(Vector3.zero, MantisBodyMotion.Velocity(body, light, false), "Settled: nothing slides it downhill.");

            var enough = new MantisIntent(new Vector2(0f, still * 1.1f / speed), 0f, false, false, sprint, stalk);
            body.Tick(Step, enough.MoveMagnitude, false, false, true, sprint, stalk);
            Assert.AreEqual(MantisMoveState.Walking, body.State);
            Assert.AreEqual(still * 1.1f, MantisBodyMotion.Velocity(body, enough, false).z, 1e-4f);
        }

        [Test]
        public void AStandingMantisSettlesAgainWhenTheGapUnderItGrows()
        {
            var body = new MantisLocomotion(Tuning.Move, DefaultMantis);
            void Stand(float gap, int ticks)
            {
                for (int i = 0; i < ticks; i++)
                {
                    body.NoteFloorGap(gap);
                    body.Tick(Step, 0f, false, false, true);
                }
            }

            Stand(0.01f, 15);
            Assert.Greater(body.RestSeconds, MantisBodyMotion.SettleSeconds, "A small constant gap is rough ground.");
            Stand(0.08f, 1);
            Assert.Less(body.RestSeconds, MantisBodyMotion.SettleSeconds, "It turned across the slope.");
            Stand(0.08f, 15);
            Assert.Greater(body.RestSeconds, MantisBodyMotion.SettleSeconds, "It never presses forever.");
            Stand(0f, 1);
            Stand(0.05f, 1);
            Assert.Less(body.RestSeconds, MantisBodyMotion.SettleSeconds, "Measured from the closest it has been since.");
        }

        [Test]
        public void SettlingClosesTheGroundProbesReach()
        {
            const float ShippedProbe = 0.15f;
            Assert.GreaterOrEqual(MantisBodyMotion.SettleSpeed * MantisBodyMotion.SettleSeconds, ShippedProbe);
        }

        [Test]
        public void APounceIsSpottedFromTheCooldownButNotOnJoining()
        {
            var watch = new MantisPounceWatch();
            Assert.IsFalse(watch.Observe(0.2f), "Joined during a cooldown.");
            Assert.IsFalse(watch.Observe(0.6f));
            Assert.IsFalse(watch.Observe(1f));
            Assert.IsFalse(watch.Observe(1f));
            Assert.IsTrue(watch.Observe(0.1f), "Even if the first update after take-off is late.");
            Assert.IsFalse(watch.Observe(0.1f));
            Assert.IsFalse(watch.Observe(0.15f));
        }

        // ---------- Reeds ----------

        [Test]
        public void EveryReedBedHidesAMantisWhateverTheGroundHeight()
        {
            var beds = new[] { new MarshReedBed(new Vector2(0f, 0f), 1f), new MarshReedBed(new Vector2(10f, -5f), 2f) };
            Assert.IsTrue(MantisReeds.InBed(beds, new Vector3(11f, 7.3f, -5f)));
            Assert.IsTrue(MantisReeds.InBed(beds, new Vector3(0.5f, -2f, 0.5f)));
            Assert.IsFalse(MantisReeds.InBed(beds, new Vector3(12.1f, 0f, -5f)));
            Assert.IsFalse(MantisReeds.InBed(null, Vector3.zero));
        }

        [Test]
        public void AMantisStandingUnderTheReedZonesFloorIsStillInTheReeds()
        {
            var go = new GameObject("Reeds");
            try
            {
                HabitatZone zone = go.AddComponent<HabitatZone>();
                go.transform.position = new Vector3(26f, 0.9f, 12f);
                zone.Configure(SpeciesId.PrayingMantis, LifeStageId.Adult, new Vector3(4f, 1f, 4f), 0f, false);
                var feet = new Vector3(27f, 0f, 12f);
                Assert.IsFalse(zone.Contains(feet), "The zone's box starts above the ground.");
                Assert.IsTrue(MantisReeds.InZone(zone, feet));
                Assert.IsFalse(MantisReeds.InZone(zone, new Vector3(28.5f, 0.9f, 12f)));
                Assert.IsFalse(MantisReeds.InZone(null, feet));
                Assert.IsTrue(MantisReeds.Hide(zone, null, feet));
                Assert.IsFalse(MantisReeds.Hide(null, null, feet), "The Arena has no reeds.");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        // ---------- What the player is told ----------

        [Test]
        public void TheHudSaysHowFarOffTheMantisIsNoticed()
        {
            Assert.AreEqual(100, MantisHudText.SpottedPercent(1f));
            Assert.AreEqual(50, MantisHudText.SpottedPercent(0.51f));
            Assert.AreEqual(20, MantisHudText.SpottedPercent(0.2f));
            Assert.AreEqual(100, MantisHudText.SpottedPercent(float.NaN));
            StringAssert.Contains("50%", MantisHudText.HiddenLine("Hiding...", 50));
            StringAssert.Contains("Stalking", MantisHudText.CamouflageStatus(0.6f, false, true));
            Assert.AreEqual("Hold still to hide", MantisHudText.CamouflageStatus(0f, false, true), "No cover left to keep.");
            Assert.AreNotEqual(MantisHudText.GrabStatus(MantisGrabPhase.Holding, true),
                MantisHudText.GrabStatus(MantisGrabPhase.Holding, true, true));
        }

        [Test]
        public void TheStruggleOnlyShowsForAHoldThatMashingCanBreak()
        {
            Assert.AreEqual(0.7f, Tuning.Grab.FastestMashSeconds, 1e-4f, "Eight presses, seven waits of 0.1 s.");
            Assert.IsFalse(GrabWith(DefaultMantis).CanBeMashedOut, "The default 0.5 s hold needs a dash.");
            Assert.IsTrue(GrabWith(Build(SpeciesId.PrayingMantis, Raptorial)).CanBeMashedOut);
        }

        // ---------- Tells ----------

        [Test]
        public void AnAmbushIsQuickerButAlwaysLeavesTimeToReact()
        {
            MantisGrabTuning grab = Tuning.Grab;
            Assert.Less(grab.AmbushWindUpSeconds, grab.WindUpSeconds);
            Assert.GreaterOrEqual(grab.AmbushWindUpSeconds, MantisGrabTuning.MinTelegraphSeconds);
            Assert.LessOrEqual(MantisTellPose.RearSeconds, grab.AmbushWindUpSeconds * 0.5f, "The pose is finished early.");

            var quick = new MantisGrabTuning(2.5f, 0.1f, 0.1f, 0.5f, 0.45f, 0.87f, 0.6f, 2f, 0.75f, 0.125f, 0.1f, 1f, 1.5f);
            Assert.AreEqual(0.1f, quick.AmbushWindUpSeconds, 1e-5f, "An ambush is never slower than the plain strike.");
        }

        [Test, Category("Smoke")]
        public void ADashDuringTheTellSlipsAnAmbush()
        {
            MantisGrab grab = GrabWith(DefaultMantis);
            Assert.IsTrue(grab.TryBegin(true));
            grab.Tick(0.2f);
            Assert.AreEqual(MantisGrabPhase.WindUp, grab.Phase);
            Assert.IsTrue(PvpFixtures.Dragonfly(1).TryDodge(PvpFixtures.Config, out BugCombatant dodging));
            Assert.IsTrue(grab.Tick(0.06f).ResolveDue);
            dodging = dodging.Tick(0.06f, PvpFixtures.Config);
            Assert.Greater(dodging.EvasionRemaining, 0f, "The dodge window outlasts the rest of the wind-up.");
            MantisGrabResult result = grab.Resolve(PvpFixtures.Mantis(4), dodging, 1.5f, PvpFixtures.Config, true);
            Assert.AreEqual(MantisGrabMiss.Evading, result.Miss, "Even off a perch.");
        }

        [Test]
        public void TheBodyRearsUpSnapsForwardAndSettles()
        {
            const float Never = float.PositiveInfinity;
            MantisTellPose rest = MantisTellPose.At(MantisGrabPhase.Ready, 9f, Never, 0f);
            Assert.AreEqual(0f, rest.BodyPitch, 1e-4f);
            Assert.AreEqual(0f, rest.ForelegPitch, 1e-4f);

            MantisTellPose rear = MantisTellPose.At(MantisGrabPhase.WindUp, MantisTellPose.RearSeconds, Never, 1f);
            Assert.Less(rear.BodyPitch, -10f);
            Assert.Less(rear.ForelegPitch, -20f);
            Assert.AreEqual(0f, rear.Drop, "Rearing up ends the stalk.");

            MantisTellPose snap = MantisTellPose.At(MantisGrabPhase.Recovering, 0.3f, 0f, 0f);
            Assert.Greater(snap.BodyPitch, 0f);
            Assert.Greater(snap.ForelegPitch, 30f);
            Assert.AreEqual(0f, MantisTellPose.At(MantisGrabPhase.Recovering, 1f, MantisTellPose.RecoverSeconds, 0f).ForelegPitch, 1e-3f);
            Assert.Greater(MantisTellPose.At(MantisGrabPhase.Holding, 1f, 1f, 0f).ForelegPitch, 0f, "It clutches what it holds.");

            Assert.Less(MantisTellPose.At(MantisGrabPhase.Ready, 9f, Never, 1f).Drop, 0f, "A stalk lies low.");
        }
    }
}
