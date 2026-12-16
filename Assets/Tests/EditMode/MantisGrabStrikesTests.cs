using DragonflyHunter.Core;
using NUnit.Framework;
using static DragonflyHunter.Tests.EditMode.MantisTestSupport;

namespace DragonflyHunter.Tests.EditMode
{
    public class MantisGrabStrikesTests
    {
        private static PvpCombatConfig Config => PvpFixtures.Config;

        [Test]
        public void DamageShortOfVitalityIsAHitTheDefenderHears()
        {
            BugCombatant fly = PvpFixtures.Dragonfly();
            BugStrikeResult result = MantisGrabStrikes.Damage(fly, 25f, Config);
            Assert.AreEqual(StrikeOutcome.Hit, result.Outcome);
            Assert.AreEqual(25f, result.Damage, 1e-4f);
            Assert.AreEqual(fly.Vitality - 25f, result.DefenderVitality, 1e-4f);
            Assert.IsTrue(result.Committed, "Committed, so the victim is told.");
            Assert.IsTrue(result.UpdatesVitality);
            Assert.AreEqual(0f, result.AttackerCooldown, "A grab never starts the mantis's bite cooldown.");
            Assert.IsFalse(result.Reward.Granted);

            BugCombatant after = fly.ApplyDefender(result);
            Assert.AreEqual(fly.Vitality - 25f, after.Vitality, 1e-4f);
            Assert.IsTrue(after.IsAlive);
        }

        [Test]
        public void TheKillingStepIsAMealWithThePlayerReward()
        {
            BugCombatant moth = PvpFixtures.Moth();
            BugStrikeResult result = MantisGrabStrikes.Damage(moth, moth.Vitality + 50f, Config);
            Assert.AreEqual(StrikeOutcome.Eaten, result.Outcome);
            Assert.AreEqual(moth.Vitality, result.Damage, 1e-4f, "Capped at what was left.");
            Assert.AreEqual(0f, result.DefenderVitality);
            Assert.IsTrue(result.Reward.Granted);
            Assert.IsTrue(result.Reward.VictimWasPlayer);
            Assert.AreEqual(Config.PlayerKillEcoPoints, result.Reward.EcoPoints);
            Assert.AreEqual(Config.PlayerHungerFraction, result.Reward.HungerFraction, 1e-6f);
            Assert.IsFalse(moth.ApplyDefender(result).IsAlive);
        }

        [Test]
        public void AnNpcMealPaysTheNpcReward()
        {
            BugCombatant npc = PvpFixtures.Dragonfly(7, false);
            BugStrikeResult result = MantisGrabStrikes.Damage(npc, npc.Vitality, Config);
            Assert.IsTrue(result.Eaten);
            Assert.IsFalse(result.Reward.VictimWasPlayer);
            Assert.AreEqual(Config.NpcKillEcoPoints, result.Reward.EcoPoints);
        }

        [TestCase(0f)]
        [TestCase(-5f)]
        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        public void BadOrEmptyDamageChangesNothing(float damage)
        {
            BugStrikeResult result = MantisGrabStrikes.Damage(PvpFixtures.Dragonfly(), damage, Config);
            Assert.AreEqual(StrikeOutcome.Invalid, result.Outcome);
            Assert.IsFalse(result.UpdatesVitality);
            Assert.IsFalse(result.Committed);
        }

        [Test]
        public void ADeadBugCannotBeEatenTwice()
        {
            BugCombatant fly = PvpFixtures.Dragonfly();
            BugCombatant dead = fly.ApplyDefender(MantisGrabStrikes.Damage(fly, fly.Vitality, Config));
            Assert.IsFalse(MantisGrabStrikes.Damage(dead, 10f, Config).UpdatesVitality);
        }

        [Test]
        public void AFullRaptorialHoldAppliedStepByStepMatchesTheGrabsOwnBudget()
        {
            MantisGrab grab = GrabWith(Build(SpeciesId.PrayingMantis, Raptorial));
            WindUp(grab);
            BugCombatant fly = PvpFixtures.Dragonfly();
            MantisGrabResult latch = grab.Resolve(PvpFixtures.Mantis(), fly, 1f, Config);
            Assert.IsTrue(latch.Connected);
            fly = fly.ApplyDefender(MantisGrabStrikes.Damage(fly, latch.LatchDamage, Config));

            int guard = 0;
            while (grab.IsHolding && guard++ < 500)
            {
                grab.NotifyVictimVitality(fly.Vitality);
                MantisGrabTick tick = grab.Tick(0.05f);
                BugStrikeResult step = MantisGrabStrikes.Damage(fly, tick.Damage, Config);
                if (step.UpdatesVitality) fly = fly.ApplyDefender(step);
            }
            Assert.IsTrue(fly.IsAlive, "One raptorial grab alone never kills an adult dragonfly.");
            Assert.Greater(fly.Vitality, 0f);
            Assert.AreEqual(MantisGrabRelease.Expired, grab.LastRelease);
        }

        [Test]
        public void AVictimHurtByAnotherBugDiesToTheHoldAndTheHoldReportsTheKill()
        {
            MantisGrab grab = GrabWith(Build(SpeciesId.PrayingMantis, Raptorial));
            WindUp(grab);
            BugCombatant moth = PvpFixtures.Moth();
            MantisGrabResult latch = grab.Resolve(PvpFixtures.Mantis(), moth, 1f, Config);
            moth = moth.ApplyDefender(MantisGrabStrikes.Damage(moth, latch.LatchDamage, Config));
            moth = moth.WithVitality(5f);

            bool eaten = false;
            int guard = 0;
            while (grab.IsHolding && guard++ < 500)
            {
                grab.NotifyVictimVitality(moth.Vitality);
                MantisGrabTick tick = grab.Tick(0.05f);
                BugStrikeResult step = MantisGrabStrikes.Damage(moth, tick.Damage, Config);
                if (!step.UpdatesVitality) continue;
                moth = moth.ApplyDefender(step);
                eaten |= step.Eaten;
            }
            Assert.IsTrue(eaten);
            Assert.AreEqual(MantisGrabRelease.VictimKilled, grab.LastRelease);
        }
    }
}
