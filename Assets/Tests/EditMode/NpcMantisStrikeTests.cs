using DragonflyHunter.Core;
using NUnit.Framework;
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
        }

        [Test]
        public void APerchedDragonflyGetsAMomentThenDiesIfItStays()
        {
            NpcMantisStrike strike = Strike();
            Assert.IsFalse(strike.TryBegin(Prey, true, NpcMantisStrike.PerchPauseSeconds * 0.9f));
            Assert.IsFalse(strike.IsWindingUp);
            Assert.IsTrue(strike.TryBegin(Prey, true, NpcMantisStrike.PerchPauseSeconds * 0.2f));
            UntilDue(strike);
            Assert.IsTrue(strike.Snatches(true));
            Assert.IsFalse(strike.Snatches(false), "It took off again: an ordinary bite.");
            MantisGrabResult result = strike.Snatch(PvpFixtures.Mantis(4), PvpFixtures.Dragonfly(Prey), 1.5f, PvpFixtures.Config);
            Assert.IsTrue(result.VictimKilled);
        }

        [Test]
        public void ADragonflyThatLandsDuringTheWindUpIsBittenNotSnatched()
        {
            NpcMantisStrike strike = Strike();
            Assert.IsTrue(strike.TryBegin(Prey, false, Step), "It is still in the air.");
            UntilDue(strike);
            Assert.IsFalse(strike.Snatches(true));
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
    }
}
