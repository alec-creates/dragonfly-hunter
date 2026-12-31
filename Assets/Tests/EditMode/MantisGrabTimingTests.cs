using DragonflyHunter.Core;
using NUnit.Framework;
using static DragonflyHunter.Tests.EditMode.MantisTestSupport;

namespace DragonflyHunter.Tests.EditMode
{
    public class MantisGrabTimingTests
    {
        private static MantisGrabResult ResolveOn(MantisGrab grab, BugCombatant defender, float distance = 1.5f, BugCombatant? attacker = null)
        {
            return grab.Resolve(attacker ?? PvpFixtures.Mantis(4), defender, distance, PvpFixtures.Config);
        }

        [Test]
        public void WindUpTakesItsTuningTimeThenAwaitsResolve()
        {
            MantisGrab grab = GrabWith(DefaultMantis);
            Assert.IsTrue(grab.TryBegin(false));
            Assert.AreEqual(MantisGrabPhase.WindUp, grab.Phase);
            Assert.IsFalse(grab.Tick(0.3f).ResolveDue);
            Assert.AreEqual(MantisGrabPhase.WindUp, grab.Phase);
            Assert.IsTrue(grab.Tick(0.06f).ResolveDue);
            Assert.AreEqual(MantisGrabPhase.Resolving, grab.Phase);
        }

        [Test]
        public void AmbushShortensTheWindUp()
        {
            MantisGrab ambush = GrabWith(DefaultMantis);
            ambush.TryBegin(true);
            ambush.Tick(0.24f);
            Assert.AreEqual(MantisGrabPhase.WindUp, ambush.Phase, "Even an ambush leaves the victim time to react.");
            Assert.IsTrue(ambush.Tick(0.02f).ResolveDue);

            MantisGrab plain = GrabWith(DefaultMantis);
            plain.TryBegin(false);
            plain.Tick(0.26f);
            Assert.AreEqual(MantisGrabPhase.WindUp, plain.Phase, "The same time is not enough without the ambush.");
        }

        [Test]
        public void ABuildWithoutGrabForelegsCannotStartOne()
        {
            Assert.IsFalse(GrabWith(PartsEvolutionService.DefaultBuild(SpeciesId.Dragonfly)).TryBegin(false));
            Assert.IsFalse(GrabWith(PartsEvolutionService.DefaultBuild(SpeciesId.Moth)).TryBegin(false));
            Assert.IsFalse(GrabWith(null).TryBegin(false));
            Assert.IsTrue(GrabWith(Build(SpeciesId.Dragonfly, "ma_grasping_forelegs")).TryBegin(false),
                "Any species wearing grab forelegs can grab.");
        }

        [Test]
        public void CannotStartWhileBusyOrOnCooldown()
        {
            MantisGrab grab = GrabWith(DefaultMantis);
            Assert.IsTrue(grab.TryBegin(false));
            Assert.IsFalse(grab.TryBegin(false), "Already winding up.");
            grab.Tick(1f);
            grab.ResolveNoTarget();
            Assert.AreEqual(MantisGrabPhase.Recovering, grab.Phase);
            Assert.IsFalse(grab.TryBegin(false), "On cooldown after a miss.");
        }

        [Test, Category("Smoke")]
        public void OutOfRangeMissesAndEntersRecovery()
        {
            MantisGrab grab = GrabWith(Build(SpeciesId.PrayingMantis, Raptorial));
            WindUp(grab);
            MantisGrabResult result = ResolveOn(grab, PvpFixtures.Dragonfly(1), 5f);
            Assert.IsFalse(result.Connected);
            Assert.AreEqual(MantisGrabMiss.OutOfRange, result.Miss);
            Assert.AreEqual(MantisGrabPhase.Recovering, grab.Phase);
            grab.Tick(0.7f);
            Assert.AreEqual(MantisGrabPhase.Ready, grab.Phase);
        }

        [Test]
        public void SlowMissRecoveryMakesGraspingForelegsRecoverLonger()
        {
            MantisGrab grasping = GrabWith(DefaultMantis);
            MantisGrab raptorial = GrabWith(Build(SpeciesId.PrayingMantis, Raptorial));
            foreach (MantisGrab grab in new[] { grasping, raptorial })
            {
                WindUp(grab);
                grab.ResolveNoTarget();
            }
            Assert.Greater(grasping.RecoveryRemaining, raptorial.RecoveryRemaining);
            Assert.AreEqual(Tuning.Grab.MissRecoverySeconds * Tuning.Grab.SlowMissRecoveryScale, grasping.RecoveryRemaining, 1e-5f);
            grasping.Tick(0.7f);
            raptorial.Tick(0.7f);
            Assert.AreEqual(MantisGrabPhase.Recovering, grasping.Phase);
            Assert.AreEqual(MantisGrabPhase.Ready, raptorial.Phase);
        }

        [Test]
        public void ReachScaleStretchesTheGrabRange()
        {
            float between = Tuning.Grab.GrabRange * 1.03f;
            MantisGrab grasping = GrabWith(DefaultMantis);
            WindUp(grasping);
            Assert.AreEqual(MantisGrabMiss.OutOfRange, ResolveOn(grasping, PvpFixtures.Dragonfly(1), between).Miss);

            MantisGrab raptorial = GrabWith(Build(SpeciesId.PrayingMantis, Raptorial));
            WindUp(raptorial);
            Assert.IsTrue(ResolveOn(raptorial, PvpFixtures.Dragonfly(1), between).Connected, "Raptorial reach is 1.16 / 1.12 of the default.");
        }

        [Test]
        public void HoldSecondsFollowTheForelegs()
        {
            Assert.AreEqual(0.5f, GrabWith(DefaultMantis).HoldSeconds, 1e-5f);
            Assert.AreEqual(1f, GrabWith(Build(SpeciesId.PrayingMantis, Raptorial)).HoldSeconds, 1e-5f);
            Assert.AreEqual(0.75f, GrabWith(Build(SpeciesId.Dragonfly, Raptorial)).HoldSeconds, 1e-5f,
                "A foreign body holds at 0.75x.");
        }

        [Test]
        public void DefaultHoldDamagesAnAdultDragonflyByAboutFortyAndRaptorialByAboutSixty()
        {
            foreach (var (build, low, high) in new[] { (DefaultMantis, 35f, 45f), (Build(SpeciesId.PrayingMantis, Raptorial), 55f, 65f) })
            {
                MantisGrab grab = GrabWith(build);
                WindUp(grab);
                MantisGrabResult latch = ResolveOn(grab, PvpFixtures.Dragonfly(1));
                float total = latch.LatchDamage + RunHold(grab);
                Assert.That(total, Is.InRange(low, high), build.AbilitySeconds(PartAbility.Grab) + " s hold");
                Assert.Less(total, 100f, "A grab cannot one-shot a full-health dragonfly.");
                Assert.AreEqual(MantisGrabRelease.Expired, grab.LastRelease);
            }
        }

        [Test]
        public void HoldDamageDoesNotDependOnTheStepSize()
        {
            float fine = 0f;
            float coarse = 0f;
            foreach (float step in new[] { 0.01f, 0.2f })
            {
                MantisGrab grab = GrabWith(Build(SpeciesId.PrayingMantis, Raptorial));
                WindUp(grab);
                float total = ResolveOn(grab, PvpFixtures.Dragonfly(1)).LatchDamage + RunHold(grab, step);
                if (step < 0.1f) fine = total; else coarse = total;
            }
            Assert.AreEqual(fine, coarse, 0.5f);
        }

        [Test]
        public void RaptorialHoldBarelyOrNeverKillsAFullHealthMoth()
        {
            MantisGrab grab = GrabWith(Build(SpeciesId.PrayingMantis, Raptorial));
            WindUp(grab);
            BugCombatant moth = PvpFixtures.Moth(3);
            float total = ResolveOn(grab, moth).LatchDamage + RunHold(grab);
            Assert.That(moth.Vitality - total, Is.InRange(0f, 10f), "A 64 hp moth survives with a few points, or barely dies.");
        }

        [Test]
        public void DamageNeverExceedsTheVictimsVitality()
        {
            MantisGrab latchKills = GrabWith(DefaultMantis);
            WindUp(latchKills);
            MantisGrabResult killed = ResolveOn(latchKills, PvpFixtures.Dragonfly(1).WithVitality(10f));
            Assert.IsTrue(killed.VictimKilled);
            Assert.AreEqual(10f, killed.LatchDamage, 1e-5f);
            Assert.IsFalse(latchKills.IsHolding);
            Assert.AreEqual(MantisGrabRelease.VictimKilled, latchKills.LastRelease);

            MantisGrab holdKills = GrabWith(Build(SpeciesId.PrayingMantis, Raptorial));
            WindUp(holdKills);
            float total = ResolveOn(holdKills, PvpFixtures.Dragonfly(1).WithVitality(30f)).LatchDamage + RunHold(holdKills);
            Assert.AreEqual(30f, total, 1e-3f);
            Assert.AreEqual(MantisGrabRelease.VictimKilled, holdKills.LastRelease);
        }

        [Test]
        public void ExternalDamageLowersWhatTheHoldMayStillDeal()
        {
            MantisGrab grab = Holding(Build(SpeciesId.PrayingMantis, Raptorial));
            grab.NotifyVictimVitality(5f);
            Assert.LessOrEqual(RunHold(grab), 5f + 1e-4f);
        }

        [Test]
        public void IllegalLargeProtectedEvadingAndShieldedTargetsMiss()
        {
            var cases = new (string name, BugCombatant defender, BugCombatant? attacker, MantisGrabMiss expected)[]
            {
                ("mantis on mantis", PvpFixtures.Mantis(5), null, MantisGrabMiss.IllegalMatchup),
                ("nymph mantis on adult dragonfly", PvpFixtures.Dragonfly(1),
                    PvpFixtures.Ready(SpeciesId.PrayingMantis, LifeStageId.Nymph, 4), MantisGrabMiss.TooLarge),
                ("protected", PvpFixtures.Dragonfly(1).WithSpawnProtection(2f), null, MantisGrabMiss.Protected),
                ("dead", PvpFixtures.Dragonfly(1).WithAlive(false), null, MantisGrabMiss.TargetDead),
                ("family", PvpFixtures.Dragonfly(1, true, 7), PvpFixtures.Mantis(4, false, 7), MantisGrabMiss.LineageImmune),
                ("shielded", PvpFixtures.Dragonfly(1).WithAbsorbsIncoming(true), null, MantisGrabMiss.Absorbed),
            };
            foreach (var c in cases)
            {
                MantisGrab grab = GrabWith(DefaultMantis);
                WindUp(grab);
                MantisGrabResult result = ResolveOn(grab, c.defender, 1.5f, c.attacker);
                Assert.IsFalse(result.Connected, c.name);
                Assert.AreEqual(c.expected, result.Miss, c.name);
                Assert.AreEqual(MantisGrabPhase.Recovering, grab.Phase, c.name);
            }

            Assert.IsTrue(PvpFixtures.Dragonfly(1).TryDodge(PvpFixtures.Config, out BugCombatant dashing));
            MantisGrab evaded = GrabWith(DefaultMantis);
            WindUp(evaded);
            Assert.AreEqual(MantisGrabMiss.Evading, ResolveOn(evaded, dashing).Miss);
        }

        [Test]
        public void BadInputIsIgnoredOrMissed()
        {
            MantisGrab grab = GrabWith(DefaultMantis);
            Assert.IsTrue(grab.TryBegin(false));
            grab.Tick(float.NaN);
            grab.Tick(-1f);
            grab.Tick(float.PositiveInfinity);
            Assert.AreEqual(MantisGrabPhase.WindUp, grab.Phase);
            Assert.AreEqual(Tuning.Grab.WindUpSeconds, grab.WindUpRemaining, 1e-5f);

            grab.Tick(1f);
            Assert.AreEqual(MantisGrabMiss.Invalid, ResolveOn(grab, PvpFixtures.Dragonfly(1), float.NaN).Miss);
        }

        [Test]
        public void ResolveOutsideTheResolvePhaseDoesNothing()
        {
            MantisGrab grab = GrabWith(DefaultMantis);
            Assert.IsFalse(ResolveOn(grab, PvpFixtures.Dragonfly(1)).Resolved);
            Assert.AreEqual(MantisGrabPhase.Ready, grab.Phase);
        }
    }
}
