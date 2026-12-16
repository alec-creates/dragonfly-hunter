using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;
using static DragonflyHunter.Tests.EditMode.MantisTestSupport;

namespace DragonflyHunter.Tests.EditMode
{
    public class MantisPartsTests
    {
        private const float Step = 0.05f;

        private static MantisLocomotion Walker(PartBuild build) => new MantisLocomotion(Tuning.Move, build);

        /// <summary>Hops, then ticks airborne with glide held until the body lands or the guard runs out.</summary>
        private static List<MantisMoveState> HopAndHoldGlide(MantisLocomotion body, List<float> verticals)
        {
            var states = new List<MantisMoveState>();
            body.Tick(Step, 1f, true, false, true);
            for (int i = 0; i < 60; i++)
            {
                body.Tick(Step, 1f, false, true, false);
                states.Add(body.State);
                verticals.Add(body.VerticalVelocity);
            }
            return states;
        }

        [Test]
        public void GraspingForelegsGiveAShortGrabAndRaptorialALongerOne()
        {
            PartBuild grasping = DefaultMantis;
            PartBuild raptorial = Build(SpeciesId.PrayingMantis, Raptorial);
            Assert.IsTrue(grasping.HasAbility(PartAbility.Grab));
            Assert.IsTrue(raptorial.HasAbility(PartAbility.Grab));
            Assert.AreEqual(0.5f, grasping.AbilitySeconds(PartAbility.Grab), 1e-5f);
            Assert.AreEqual(1f, raptorial.AbilitySeconds(PartAbility.Grab), 1e-5f);
            Assert.IsTrue(grasping.HasDrawback(PartDrawback.SlowMissRecovery));
            Assert.IsTrue(raptorial.HasDrawback(PartDrawback.GrabBreaksOnHit));
            Assert.IsFalse(PartsEvolutionService.DefaultBuild(SpeciesId.Dragonfly).HasAbility(PartAbility.Grab));
            Assert.IsFalse(PartsEvolutionService.DefaultBuild(SpeciesId.Moth).HasAbility(PartAbility.Grab));
        }

        [Test]
        public void RaptorialReachScalesTheGrabRangeAgainstTheMantisDefault()
        {
            Assert.AreEqual(1f, PartStrikeScale.For(DefaultMantis, false).Reach, 1e-5f);
            Assert.AreEqual(1.16f / 1.12f, PartStrikeScale.For(Build(SpeciesId.PrayingMantis, Raptorial), false).Reach, 1e-4f);
        }

        [Test]
        public void ReedAbdomenStillGrantsThePredatorShieldFlagAndNothingElseIsAdded()
        {
            Assert.IsTrue(Build(SpeciesId.PrayingMantis, "ma_reed_abdomen").HasAbility(PartAbility.PredatorShield));
            Assert.IsFalse(DefaultMantis.HasAbility(PartAbility.PredatorShield));
        }

        [Test]
        public void MantisArenaPresetsAreStillLegalBuilds()
        {
            IReadOnlyList<ArenaPreset> presets = ArenaPresets.For(SpeciesId.PrayingMantis);
            Assert.AreEqual(3, presets.Count);
            for (int i = 0; i < presets.Count; i++)
                Assert.IsTrue(ArenaPresets.Resolve(SpeciesId.PrayingMantis, presets[i]).IsValid, presets[i].Name);
        }

        [Test]
        public void WalkingIsSlowAndGroundedHasNoVerticalSpeed()
        {
            MantisLocomotion body = Walker(DefaultMantis);
            body.Tick(Step, 1f, false, false, true);
            Assert.AreEqual(MantisMoveState.Walking, body.State);
            Assert.AreEqual(Tuning.Move.WalkSpeed, body.HorizontalSpeedCap, 1e-5f);
            Assert.Less(body.HorizontalSpeedCap, 9f, "Slower than a dragonfly's cruise.");
            Assert.AreEqual(0f, body.VerticalVelocity);
            body.Tick(Step, 0f, false, false, true);
            Assert.AreEqual(MantisMoveState.Grounded, body.State);
        }

        [Test]
        public void HopHasACooldownAndLandsBackOnTheGround()
        {
            MantisLocomotion body = Walker(DefaultMantis);
            body.Tick(Step, 1f, true, false, true);
            Assert.AreEqual(MantisMoveState.Hopping, body.State);
            Assert.AreEqual(Tuning.Move.HopImpulse, body.VerticalVelocity, 1e-5f);
            Assert.AreEqual(Tuning.Move.HopForwardSpeed, body.HorizontalSpeedCap, 1e-5f);

            for (int i = 0; i < 10; i++) body.Tick(Step, 1f, false, false, false);
            Assert.AreEqual(MantisMoveState.Hopping, body.State);
            body.Tick(Step, 1f, false, false, true);
            Assert.AreEqual(MantisMoveState.Walking, body.State, "Landed.");
            body.Tick(Step, 1f, true, false, true);
            Assert.AreEqual(MantisMoveState.Walking, body.State, "Still on cooldown, so no second hop.");
            Assert.Greater(body.HopCooldownRemaining, 0f);

            for (int i = 0; i < 40; i++) body.Tick(Step, 1f, false, false, true);
            body.Tick(Step, 1f, true, false, true);
            Assert.AreEqual(MantisMoveState.Hopping, body.State);
        }

        [Test]
        public void ATakeOffTickThatStillReportsGroundDoesNotLandTheHop()
        {
            MantisLocomotion body = Walker(DefaultMantis);
            body.Tick(Step, 1f, true, false, true);
            body.Tick(0.02f, 1f, false, false, true);
            Assert.AreEqual(MantisMoveState.Hopping, body.State);
        }

        [Test]
        public void WithoutGlidingWingsGlideHeldNeverGlidesAndNeverClimbs()
        {
            MantisLocomotion body = Walker(DefaultMantis);
            Assert.IsFalse(body.CanGlide);
            var verticals = new List<float>();
            List<MantisMoveState> states = HopAndHoldGlide(body, verticals);
            Assert.IsFalse(states.Contains(MantisMoveState.Gliding));
            float apex = 0f;
            float height = 0f;
            for (int i = 0; i < verticals.Count; i++)
            {
                height += verticals[i] * Step;
                if (height > apex) apex = height;
            }
            Assert.Less(apex, 2f, "A hop is a short arc, not flight.");
            Assert.Less(verticals[verticals.Count - 1], 0f);
        }

        [Test]
        public void GlidingWingsGlideOnlyAfterTheHopPeaksAndNeverGainAltitude()
        {
            MantisLocomotion body = Walker(Build(SpeciesId.PrayingMantis, "ma_gliding_wings"));
            Assert.IsTrue(body.CanGlide);
            var verticals = new List<float>();
            List<MantisMoveState> states = HopAndHoldGlide(body, verticals);

            int firstGlide = states.IndexOf(MantisMoveState.Gliding);
            Assert.Greater(firstGlide, 0, "Held from the first airborne tick, yet it waits until the body stops rising.");
            Assert.LessOrEqual(verticals[firstGlide], 0f);
            for (int i = firstGlide; i < states.Count; i++)
            {
                Assert.AreEqual(MantisMoveState.Gliding, states[i]);
                Assert.AreEqual(-Tuning.Move.GlideSinkRate, verticals[i], 1e-5f, "A glide only sinks, at a fixed rate.");
            }
            Assert.Less(body.HorizontalSpeedCap, Tuning.Move.GlideForwardSpeed + 1e-5f, "Wing parts only slow a mantis's glide.");
        }

        [Test]
        public void ReleasingGlideFallsAndAForeignGlidePartStillGlides()
        {
            MantisLocomotion body = Walker(Build(SpeciesId.PrayingMantis, "mo_scaled_wings"));
            Assert.IsTrue(body.CanGlide, "The ability is a flag; foreign strength does not matter.");
            var verticals = new List<float>();
            HopAndHoldGlide(body, verticals);
            Assert.AreEqual(MantisMoveState.Gliding, body.State);
            body.Tick(Step, 1f, false, false, false);
            Assert.AreNotEqual(MantisMoveState.Gliding, body.State);
            Assert.LessOrEqual(body.VerticalVelocity, 0f);
        }

        [Test]
        public void AFallWithoutAHopStartsWithNoUpwardSpeed()
        {
            MantisLocomotion body = Walker(DefaultMantis);
            body.Tick(Step, 1f, false, false, true);
            body.Tick(Step, 1f, false, false, false);
            Assert.AreEqual(MantisMoveState.Falling, body.State);
            Assert.Less(body.VerticalVelocity, 0f);
        }

        [Test]
        public void AirTimeCapCutsAnyUpwardSpeed()
        {
            var longHop = new MantisMoveTuning(3.2f, 220f, 40f, 5.5f, 1f, 0.3f, 20f, 0.05f, 4.5f, 2f);
            var body = new MantisLocomotion(longHop, DefaultMantis);
            body.Tick(Step, 1f, true, false, true);
            for (int i = 0; i < 8; i++) body.Tick(Step, 1f, false, false, false);
            Assert.LessOrEqual(body.VerticalVelocity, 0f, "Past the cap a hop cannot keep climbing.");
        }

        [Test]
        public void BadTicksAreIgnored()
        {
            MantisLocomotion body = Walker(DefaultMantis);
            body.Tick(float.NaN, 1f, true, false, true);
            body.Tick(-1f, 1f, true, false, true);
            Assert.AreEqual(MantisMoveState.Grounded, body.State);
            body.Tick(Step, float.NaN, false, false, true);
            Assert.AreEqual(MantisMoveState.Grounded, body.State);
        }

        [Test]
        public void SettingsDefaultsMatchTheTuningDefaults()
        {
            MantisSettings settings = UnityEngine.ScriptableObject.CreateInstance<MantisSettings>();
            try
            {
                MantisTuning tuning = settings.Tuning;
                Assert.AreEqual(MantisMoveTuning.Default.WalkSpeed, tuning.Move.WalkSpeed);
                Assert.AreEqual(MantisGrabTuning.Default.WindUpSeconds, tuning.Grab.WindUpSeconds);
                Assert.AreEqual(MantisCamouflageTuning.Default.StillSpeed, tuning.Camouflage.StillSpeed);
                Assert.AreEqual(SpeciesCombatTuning.MantisAdultVitality, tuning.Arena.AdultVitality);
                Assert.AreEqual(SpeciesCombatTuning.MantisAdultSize, tuning.Arena.AdultSize);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(settings);
            }
        }
    }
}
