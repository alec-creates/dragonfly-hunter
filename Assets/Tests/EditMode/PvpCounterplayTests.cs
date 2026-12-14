using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class PvpCounterplayTests
    {
        [Test]
        public void ADodgeWindowSlipsTheBiteAndCannotBeChained()
        {
            PvpCombatConfig config = PvpFixtures.Config;
            BugCombatant dragon = PvpFixtures.Dragonfly(1);
            BugCombatant moth = PvpFixtures.Moth(2);
            float vitality = moth.Vitality;

            Assert.IsTrue(moth.TryDodge(config, out moth));
            Assert.AreEqual(PreyCounterplayTuning.MothDodgeWindow, moth.EvasionRemaining, 0.0001f);
            Assert.AreEqual(1f - PreyCounterplayTuning.MothDodgeCost, moth.FleeStamina, 0.0001f);

            BugStrikeResult slipped = PvpFixtures.Strike(dragon, moth);
            Assert.AreEqual(StrikeOutcome.Evaded, slipped.Outcome);
            Assert.IsTrue(slipped.Committed);
            Assert.IsFalse(slipped.UpdatesVitality);
            Assert.AreEqual(vitality, moth.ApplyDefender(slipped).Vitality);
            Assert.Greater(dragon.ApplyAttacker(slipped).StrikeCooldownRemaining, 0f);

            Assert.IsFalse(moth.TryDodge(config, out _));
            moth = moth.Tick(PreyCounterplayTuning.MothDodgeWindow, config);
            Assert.AreEqual(0f, moth.EvasionRemaining);
            Assert.Greater(moth.DodgeCooldownRemaining, 0f);
            Assert.IsFalse(moth.TryDodge(config, out _));

            moth = moth.Tick(PreyCounterplayTuning.MothDodgeCooldown, config);
            Assert.AreEqual(0f, moth.DodgeCooldownRemaining);
            Assert.IsTrue(moth.TryDodge(config, out _));
        }

        [Test]
        public void MantisCannotDodgeAndAnEmptyBarCannotPayForOne()
        {
            Assert.IsFalse(PvpFixtures.Mantis(4).TryDodge(PvpFixtures.Config, out _));

            BugCombatant tired = PvpFixtures.Moth(2).WithFleeStamina(PreyCounterplayTuning.MothDodgeCost * 0.5f);
            Assert.IsFalse(tired.TryDodge(PvpFixtures.Config, out _));
        }

        [Test]
        public void FleeingWithStaminaCutsDamageAndAddsEscapeThenRunsOut()
        {
            PvpCombatConfig config = PvpFixtures.Config;
            BugCombatant dragon = PvpFixtures.Dragonfly(1);
            BugCombatant standing = PvpFixtures.Moth(2);
            BugCombatant fleeing = standing.WithFleeing(true);
            BugCombatant exhausted = fleeing.WithFleeStamina(0f);

            float standingDamage = PvpStrikeRules.LandedDamage(config, dragon, standing);
            float fleeingDamage = PvpStrikeRules.LandedDamage(config, dragon, fleeing);
            Assert.AreEqual(standingDamage * PreyCounterplayTuning.MothFleeDamageMultiplier, fleeingDamage, 0.001f);
            Assert.AreEqual(standingDamage, PvpStrikeRules.LandedDamage(config, dragon, exhausted), 0.001f);

            float calm = PvpStrikeRules.EscapeChance(config, dragon, standing);
            float burst = PvpStrikeRules.EscapeChance(config, dragon, fleeing);
            Assert.Greater(burst, calm);
            Assert.LessOrEqual(burst, config.MaxEscapeChance);

            float roll = (calm + burst) * 0.5f;
            Assert.AreEqual(StrikeOutcome.Hit, PvpFixtures.Strike(dragon, standing, 1f, roll).Outcome);
            Assert.AreEqual(StrikeOutcome.Escaped, PvpFixtures.Strike(dragon, fleeing, 1f, roll).Outcome);
            Assert.IsFalse(PvpFixtures.Strike(dragon, fleeing, 1f, roll).Reward.Granted);

            BugCombatant draining = fleeing.Tick(1f, config);
            Assert.AreEqual(1f - PreyCounterplayTuning.MothFleeDrain, draining.FleeStamina, 0.0001f);

            BugCombatant empty = fleeing.WithFleeStamina(0f).Tick(1f, config);
            Assert.AreEqual(0f, empty.FleeStamina, 0.0001f);

            BugCombatant resting = standing.WithFleeStamina(0.2f).Tick(1f, config);
            Assert.AreEqual(0.2f + PreyCounterplayTuning.MothFleeRegen, resting.FleeStamina, 0.0001f);
        }

        [Test]
        public void AFleeingMothSurvivesTheMantisLungeThatEatsAStandingOne()
        {
            BugCombatant mantis = PvpFixtures.Mantis(4, ambush: true);
            BugCombatant standing = PvpFixtures.Moth(2);
            BugCombatant fleeing = standing.WithFleeing(true);

            Assert.AreEqual(StrikeOutcome.Eaten, PvpFixtures.Strike(mantis, standing).Outcome);
            BugStrikeResult slipped = PvpFixtures.Strike(mantis, fleeing);
            Assert.AreEqual(StrikeOutcome.Hit, slipped.Outcome);
            Assert.Greater(slipped.DefenderVitality, 0f);
        }
    }
}
