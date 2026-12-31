using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;
using static DragonflyHunter.Tests.EditMode.MantisTestSupport;

namespace DragonflyHunter.Tests.EditMode
{
    /// <summary>An NPC mantis strikes by the player mantis's rules: a tell first, then a hit that can still be slipped.</summary>
    public class NpcMantisStrikeTests
    {
        private const float Step = 0.02f;
        private const int Prey = 1;

        private static NpcMantisStrike Strike() => new NpcMantisStrike(Tuning.Grab, DefaultMantis);

        /// <summary>Ticks a started strike until it is due and returns how long that took.</summary>
        private static float UntilDue(NpcMantisStrike strike)
        {
            for (int i = 1; i < 200; i++)
                if (strike.Tick(Step)) return i * Step;
            Assert.Fail("The strike never came.");
            return 0f;
        }

        private static NpcMantisStrike Due()
        {
            NpcMantisStrike strike = Strike();
            Assert.IsTrue(strike.TryBegin(Prey, false, Step));
            UntilDue(strike);
            return strike;
        }

        [Test]
        public void EveryStrikeIsTelegraphedFirst()
        {
            NpcMantisStrike strike = Strike();
            Assert.IsFalse(strike.Tick(Step), "Nothing is due before it rears up.");
            Assert.IsTrue(strike.TryBegin(Prey, false, Step));
            Assert.IsTrue(strike.IsWindingUp);
            float seconds = UntilDue(strike);
            Assert.GreaterOrEqual(seconds, MantisGrabTuning.MinTelegraphSeconds);
            Assert.AreEqual(Tuning.Grab.WindUpSeconds, seconds, Step * 1.5f);
        }

        [Test]
        public void NoTuningMakesTheTellShorterThanTheMinimum()
        {
            var hasty = new MantisGrabTuning(2.5f, 0.1f, 0.05f, 0.5f, 0.45f, 0.87f, 0.6f, 2f, 0.75f, 0.125f, 0.1f, 1f, 1.5f);
            var strike = new NpcMantisStrike(hasty, DefaultMantis);
            Assert.IsTrue(strike.TryBegin(Prey, false, Step));
            Assert.GreaterOrEqual(UntilDue(strike), MantisGrabTuning.MinTelegraphSeconds - 1e-4f);
        }

        [Test]
        public void APerchedDragonflyGetsAMomentBeforeTheWindUp()
        {
            NpcMantisStrike strike = Strike();
            float waited = 0f;
            while (!strike.TryBegin(Prey, true, Step))
            {
                waited += Step;
                Assert.IsFalse(strike.IsWindingUp);
                Assert.Less(waited, 2f);
            }
            Assert.AreEqual(NpcMantisStrike.PerchPauseSeconds, waited, Step * 1.5f);
        }

        [Test]
        public void LeavingOrAnotherDragonflyLandingStartsTheMomentAgain()
        {
            NpcMantisStrike strike = Strike();
            Assert.IsFalse(strike.TryBegin(Prey, true, 0.5f));
            strike.LoseSight();
            Assert.IsFalse(strike.TryBegin(Prey, true, 0.5f), "It flew off and came back.");
            Assert.IsFalse(strike.TryBegin(Prey + 1, true, 0.5f), "Not the one it was watching.");
            Assert.IsTrue(strike.TryBegin(Prey + 1, true, 0.5f));
        }

        [Test]
        public void APerchedDragonflyCaughtByItDies()
        {
            BugCombatant prey = PvpFixtures.Dragonfly(Prey);
            NpcMantisStrike strike = Due();
            MantisGrabResult result = strike.Snatch(PvpFixtures.Mantis(4), prey, 1.5f, PvpFixtures.Config);
            Assert.IsTrue(result.Connected);
            Assert.IsTrue(result.VictimKilled);
            Assert.AreEqual(prey.Vitality, result.LatchDamage, 1e-3f);
            Assert.IsFalse(strike.IsWindingUp, "An NPC never holds.");
        }

        [Test]
        public void ADodgeAShieldProtectionOrDistanceStillStopsIt()
        {
            BugCombatant prey = PvpFixtures.Dragonfly(Prey);
            Assert.IsTrue(prey.TryDodge(PvpFixtures.Config, out BugCombatant dodging));
            Assert.AreEqual(MantisGrabMiss.Evading, Snatch(dodging, 1.5f).Miss);
            Assert.AreEqual(MantisGrabMiss.Absorbed, Snatch(prey.WithAbsorbsIncoming(true), 1.5f).Miss);
            Assert.AreEqual(MantisGrabMiss.Protected, Snatch(prey.WithSpawnProtection(1f), 1.5f).Miss);
            Assert.AreEqual(MantisGrabMiss.OutOfRange, Snatch(prey, 3f).Miss);
        }

        private static MantisGrabResult Snatch(in BugCombatant prey, float distance) =>
            Due().Snatch(PvpFixtures.Mantis(4), prey, distance, PvpFixtures.Config);

        [Test]
        public void AfterAStrikeItRecoversBeforeTheNextWindUp()
        {
            NpcMantisStrike strike = Due();
            strike.Finish();
            Assert.IsFalse(strike.IsWindingUp);
            Assert.AreEqual(0f, strike.SinceStrike);
            Assert.IsFalse(strike.TryBegin(Prey, false, Step));
            // The default forelegs may carry Slow Miss Recovery.
            float recovery = Tuning.Grab.MissRecoverySeconds * Tuning.Grab.SlowMissRecoveryScale;
            Assert.Less(recovery, MantisRules.LungeCooldown, "The lunge cooldown is what paces it.");
            for (float t = 0f; t < recovery + Step; t += Step) Assert.IsFalse(strike.Tick(Step));
            Assert.IsTrue(strike.TryBegin(Prey, false, Step));
        }

        [Test]
        public void ASpentLungeCoolsDownAndBreaksCoverWhetherItHitOrNot()
        {
            var npc = new MantisAmbushTracker();
            npc.Tick(3f, 0f);
            Assert.IsTrue(npc.IsLungeReady);
            npc.SpendLunge();
            Assert.AreEqual(0f, npc.AmbushCharge);
            Assert.AreEqual(MantisRules.LungeCooldown, npc.LungeCooldownRemaining, 1e-5f);
            Assert.IsFalse(npc.HasLandedAmbush);
        }

        [Test]
        public void TheRearUpIsReadBackFromTheBodysTilt()
        {
            const float Never = float.PositiveInfinity;
            Assert.IsTrue(Reads(MantisTellPose.At(MantisGrabPhase.WindUp, MantisTellPose.RearSeconds, Never, 0f)));
            Assert.IsFalse(Reads(MantisTellPose.At(MantisGrabPhase.Ready, 9f, Never, 0f)), "At rest.");
            Assert.IsFalse(Reads(MantisTellPose.At(MantisGrabPhase.Recovering, 9f, 0f, 0f)), "Snapped forward.");
        }

        private static bool Reads(in MantisTellPose pose)
        {
            // Unity's pitch: positive turns the nose down.
            float pitch = pose.BodyPitch * Mathf.Deg2Rad;
            return MantisTellPose.IsRearedUp(new Vector3(0f, -Mathf.Sin(pitch), Mathf.Cos(pitch)));
        }
    }
}
