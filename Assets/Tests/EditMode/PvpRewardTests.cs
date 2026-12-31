using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class PvpRewardTests
    {
        [Test]
        public void EatingAPlayerFillsMoreThanEatingAnNpc()
        {
            BugStrikeResult player = Eat(PvpFixtures.Dragonfly(1), PvpFixtures.Moth(2, true));
            BugStrikeResult npc = Eat(PvpFixtures.Dragonfly(3), PvpFixtures.Moth(4, false));

            Assert.IsTrue(player.Reward.Granted);
            Assert.IsTrue(npc.Reward.Granted);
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
    }
}
