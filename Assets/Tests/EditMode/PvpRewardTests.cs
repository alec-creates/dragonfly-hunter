using System;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class PvpRewardTests
    {
        [Test]
        public void EatingAPlayerPaysMoreThanEatingAnNpc()
        {
            BugStrikeResult player = Eat(PvpFixtures.Dragonfly(1), PvpFixtures.Moth(2, true));
            BugStrikeResult npc = Eat(PvpFixtures.Dragonfly(3), PvpFixtures.Moth(4, false));

            Assert.IsTrue(player.Reward.Granted);
            Assert.IsTrue(npc.Reward.Granted);
            Assert.AreEqual(PvpCombatConfig.DefaultPlayerKillEcoPoints, player.Reward.EcoPoints);
            Assert.AreEqual(PvpCombatConfig.DefaultNpcKillEcoPoints, npc.Reward.EcoPoints);
            Assert.Greater(player.Reward.EcoPoints, npc.Reward.EcoPoints);
            Assert.AreEqual(PvpCombatConfig.DefaultPlayerHungerFraction, player.Reward.HungerFraction);
            Assert.AreEqual(PvpCombatConfig.DefaultNpcHungerFraction, npc.Reward.HungerFraction);
            Assert.Greater(player.Reward.HungerFraction, npc.Reward.HungerFraction);
            Assert.IsTrue(player.Reward.VictimWasPlayer);
            Assert.IsFalse(npc.Reward.VictimWasPlayer);

            BugStrikeResult chip = PvpFixtures.Strike(PvpFixtures.Dragonfly(1), PvpFixtures.Moth(2));
            Assert.AreEqual(StrikeOutcome.Hit, chip.Outcome);
            Assert.IsFalse(chip.Reward.Granted);

            BugStrikeResult slip = PvpFixtures.Strike(PvpFixtures.Dragonfly(1), PvpFixtures.Dragonfly(8), 1f, 0f);
            Assert.AreEqual(StrikeOutcome.Escaped, slip.Outcome);
            Assert.IsFalse(slip.Reward.Granted);
        }

        [Test]
        public void AssistsPayTheHelpersAndNotTheKillerOrTheFamily()
        {
            PvpCombatConfig config = PvpFixtures.Config;
            DamageContribution[] even =
            {
                Row(1, 10f),
                Row(2, 10f),
            };
            AssistReward[] buffer = new AssistReward[4];
            int count = AssistRules.Resolve(1, 0, config.PlayerKillEcoPoints, even, config, buffer);
            Assert.AreEqual(1, count);
            Assert.AreEqual(2, buffer[0].AttackerId);
            Assert.AreEqual(2, buffer[0].EcoPoints);

            DamageContribution[] chip =
            {
                Row(1, 85f),
                Row(2, 15f),
            };
            count = AssistRules.Resolve(1, 0, config.PlayerKillEcoPoints, chip, config, buffer);
            Assert.AreEqual(1, count);
            Assert.AreEqual(1, buffer[0].EcoPoints);

            DamageContribution[] tooSmall =
            {
                Row(1, 90f),
                Row(2, 10f),
            };
            Assert.AreEqual(0, AssistRules.Resolve(1, 0, config.PlayerKillEcoPoints, tooSmall, config, buffer));

            DamageContribution[] merged =
            {
                Row(2, 10f),
                Row(1, 70f),
                Row(2, 20f, secondsAgo: 2f),
            };
            count = AssistRules.Resolve(1, 0, config.PlayerKillEcoPoints, merged, config, buffer);
            Assert.AreEqual(1, count);
            Assert.AreEqual(2, buffer[0].AttackerId);
            Assert.AreEqual(1, buffer[0].EcoPoints);

            DamageContribution[] family =
            {
                new DamageContribution(1, 1, SpeciesId.Dragonfly, true, 50f, 1f),
                new DamageContribution(9, 7, SpeciesId.Dragonfly, true, 50f, 1f),
                new DamageContribution(2, 2, SpeciesId.Moth, true, 50f, 1f),
            };
            count = AssistRules.Resolve(1, 7, config.PlayerKillEcoPoints, family, config, buffer);
            Assert.AreEqual(1, count);
            Assert.AreEqual(2, buffer[0].AttackerId);
            Assert.AreEqual(2, buffer[0].EcoPoints);

            DamageContribution[] stale =
            {
                Row(1, 10f),
                Row(2, 10f, secondsAgo: config.AssistWindowSeconds + 0.01f),
            };
            Assert.AreEqual(0, AssistRules.Resolve(1, 0, config.PlayerKillEcoPoints, stale, config, buffer));

            DamageContribution[] unaffiliated =
            {
                new DamageContribution(1, 0, SpeciesId.Dragonfly, false, 10f, 0f),
                new DamageContribution(2, 0, SpeciesId.Dragonfly, false, 10f, 0f),
            };
            count = AssistRules.Resolve(1, 0, config.NpcKillEcoPoints, unaffiliated, config, buffer);
            Assert.AreEqual(1, count);
            Assert.AreEqual(2, buffer[0].AttackerId);

            Assert.AreEqual(0, AssistRules.Resolve(
                1, 0, config.PlayerKillEcoPoints, even, PvpFixtures.WithAssistFraction(0f), buffer));

            Assert.Throws<ArgumentException>(() =>
                AssistRules.Resolve(1, 0, config.PlayerKillEcoPoints, even, config, Span<AssistReward>.Empty));
        }

        private static BugStrikeResult Eat(BugCombatant attacker, BugCombatant defender)
        {
            PvpCombatConfig config = PvpFixtures.Config;
            BugStrikeResult result = default;
            for (int i = 0; i < 6; i++)
            {
                result = PvpStrikeRules.Resolve(attacker, defender, 1f, 1f, config);
                if (result.Eaten) return result;
                defender = defender.ApplyDefender(result);
                attacker = attacker.ApplyAttacker(result);
                attacker = attacker.Tick(attacker.StrikeCooldownRemaining, config);
            }

            Assert.Fail("The bite never killed.");
            return result;
        }

        private static DamageContribution Row(int id, float damage, float secondsAgo = 1f)
        {
            return new DamageContribution(id, 0, SpeciesId.Dragonfly, true, damage, secondsAgo);
        }
    }
}
