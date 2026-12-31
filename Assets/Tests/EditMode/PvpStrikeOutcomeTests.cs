using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class PvpStrikeOutcomeTests
    {
        [Test]
        public void DragonflyBitesAMothAndTheSecondBiteEats()
        {
            BugCombatant dragon = PvpFixtures.Dragonfly(1);
            BugCombatant moth = PvpFixtures.Moth(2, true);

            BugStrikeResult first = PvpFixtures.Strike(dragon, moth);
            Assert.AreEqual(StrikeOutcome.Hit, first.Outcome);
            Assert.IsFalse(first.Killed);
            Assert.IsFalse(first.Reward.Granted);
            Assert.Greater(first.Damage, 0f);
            Assert.Less(first.DefenderVitality, moth.Vitality);

            moth = moth.ApplyDefender(first);
            dragon = dragon.ApplyAttacker(first);
            dragon = dragon.Tick(dragon.StrikeCooldownRemaining, PvpFixtures.Config);

            BugStrikeResult second = PvpFixtures.Strike(dragon, moth);
            Assert.AreEqual(StrikeOutcome.Eaten, second.Outcome);
            Assert.IsTrue(second.Killed);
            Assert.IsTrue(second.Eaten);
            Assert.AreEqual(0f, second.DefenderVitality);
            moth = moth.ApplyDefender(second);
            Assert.IsFalse(moth.IsAlive);
            Assert.AreEqual(0f, moth.Vitality);
        }

        [Test, Category("Smoke")]
        public void MothCannotBiteAndMantisStillNeedsAnAmbush()
        {
            BugCombatant dragon = PvpFixtures.Dragonfly(1);
            BugCombatant moth = PvpFixtures.Moth(2);
            BugCombatant mantis = PvpFixtures.Mantis(3, ambush: false);
            BugCombatant hidden = PvpFixtures.Mantis(4, ambush: true);

            Assert.IsFalse(PvpStrikeRules.IsLegalMatchup(SpeciesId.Moth, SpeciesId.Dragonfly, PvpFixtures.Config));
            Assert.AreEqual(StrikeOutcome.IllegalMatchup, PvpFixtures.Strike(moth, dragon, 0f).Outcome);
            Assert.AreEqual(StrikeOutcome.IllegalMatchup, PvpFixtures.Strike(moth, PvpFixtures.Moth(6), 0f).Outcome);
            Assert.AreEqual(StrikeOutcome.IllegalMatchup, PvpFixtures.Strike(dragon, mantis).Outcome);
            Assert.AreEqual(StrikeOutcome.IllegalMatchup, PvpFixtures.Strike(mantis, hidden).Outcome);

            Assert.IsTrue(PvpStrikeRules.IsLegalMatchup(SpeciesId.PrayingMantis, SpeciesId.Dragonfly, PvpFixtures.Config));
            Assert.AreEqual(StrikeOutcome.AmbushRequired, PvpFixtures.Strike(mantis, dragon).Outcome);

            BugStrikeResult ambush = PvpFixtures.Strike(hidden, dragon);
            Assert.AreEqual(StrikeOutcome.Hit, ambush.Outcome);
            Assert.Greater(ambush.Damage, 0f);
            Assert.Less(ambush.DefenderVitality, dragon.Vitality);
            Assert.Greater(ambush.DefenderVitality, 0f);
        }

        [Test, Category("Smoke")]
        public void RangeAndCooldownGateTheSwing()
        {
            BugCombatant dragon = PvpFixtures.Dragonfly(1);
            BugCombatant moth = PvpFixtures.Moth(2);
            float range = PvpFixtures.Config.TuningFor(SpeciesId.Dragonfly)
                .TryGetStage(LifeStageId.Adult, out StageCombatTuning adult)
                ? adult.StrikeRange
                : 0f;

            Assert.AreEqual(StrikeOutcome.Hit, PvpFixtures.Strike(dragon, moth, range).Outcome);
            Assert.AreEqual(StrikeOutcome.OutOfRange, PvpFixtures.Strike(dragon, moth, range + 0.05f).Outcome);

            BugStrikeResult hit = PvpFixtures.Strike(dragon, moth);
            dragon = dragon.ApplyAttacker(hit);
            Assert.Greater(dragon.StrikeCooldownRemaining, 0f);

            BugStrikeResult cooled = PvpFixtures.Strike(dragon, moth);
            Assert.AreEqual(StrikeOutcome.OnCooldown, cooled.Outcome);
            Assert.IsFalse(cooled.Committed);
            Assert.AreEqual(dragon.StrikeCooldownRemaining, dragon.ApplyAttacker(cooled).StrikeCooldownRemaining);

            dragon = dragon.Tick(dragon.StrikeCooldownRemaining, PvpFixtures.Config);
            Assert.AreEqual(0f, dragon.StrikeCooldownRemaining);
            Assert.AreEqual(StrikeOutcome.Hit, PvpFixtures.Strike(dragon, moth).Outcome);
        }

        [Test]
        public void EqualAdultsAreNotACoinFlip()
        {
            BugCombatant attacker = PvpFixtures.Dragonfly(1);
            BugCombatant defender = PvpFixtures.Dragonfly(2);
            PvpCombatConfig config = PvpFixtures.Config;

            for (int i = 0; i < 3; i++)
            {
                BugStrikeResult hit = PvpFixtures.Strike(attacker, defender);
                Assert.AreEqual(StrikeOutcome.Hit, hit.Outcome);
                Assert.AreEqual(SpeciesCombatTuning.DragonflyAdultDamage, hit.Damage, 0.001f);
                defender = defender.ApplyDefender(hit);
                attacker = attacker.ApplyAttacker(hit);
                attacker = attacker.Tick(attacker.StrikeCooldownRemaining, config);
            }

            Assert.Greater(defender.Vitality, 0f);
            BugStrikeResult kill = PvpFixtures.Strike(attacker, defender);
            Assert.AreEqual(StrikeOutcome.Eaten, kill.Outcome);
            Assert.AreEqual(defender.Vitality, kill.Damage, 0.001f);
        }

        [Test]
        public void TheSameInputsResolveTheSameWay()
        {
            BugCombatant attacker = PvpFixtures.Dragonfly(1);
            BugCombatant defender = PvpFixtures.Moth(2);
            BugStrikeResult first = PvpFixtures.Strike(attacker, defender, 1.25f, 0.4f);
            BugStrikeResult second = PvpFixtures.Strike(attacker, defender, 1.25f, 0.4f);

            Assert.AreEqual(first.Outcome, second.Outcome);
            Assert.AreEqual(first.Damage, second.Damage);
            Assert.AreEqual(first.DefenderVitality, second.DefenderVitality);
            Assert.AreEqual(first.AttackerCooldown, second.AttackerCooldown);
        }

        [Test]
        public void APlateEatsTheWholeStrike()
        {
            BugCombatant dragon = PvpFixtures.Dragonfly(1);
            BugCombatant moth = PvpFixtures.Moth(2).WithAbsorbsIncoming(true);

            BugStrikeResult result = PvpFixtures.Strike(dragon, moth);
            Assert.AreEqual(StrikeOutcome.Absorbed, result.Outcome);
            Assert.IsTrue(result.Committed);
            Assert.IsFalse(result.UpdatesVitality);
            Assert.IsFalse(result.Reward.Granted);
            Assert.AreEqual(moth.Vitality, moth.ApplyDefender(result).Vitality);
            Assert.Greater(dragon.ApplyAttacker(result).StrikeCooldownRemaining, 0f);
        }
    }
}
