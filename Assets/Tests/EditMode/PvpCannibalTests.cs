using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class PvpCannibalTests
    {
        [Test]
        public void ALargerDragonflyHitsHarderAndTheSmallerOneCanSlip()
        {
            PvpCombatConfig config = PvpFixtures.Config;
            BugCombatant adult = PvpFixtures.Dragonfly(1);
            BugCombatant nymph = PvpFixtures.Nymph(2);
            BugCombatant elder = PvpFixtures.Dragonfly(3, instar: 3);

            float adultOnNymph = PvpStrikeRules.LandedDamage(config, adult, nymph);
            float nymphOnAdult = PvpStrikeRules.LandedDamage(config, nymph, adult);
            float elderOnAdult = PvpStrikeRules.LandedDamage(config, elder, adult);

            Assert.Greater(adultOnNymph, SpeciesCombatTuning.DragonflyAdultDamage);
            Assert.Less(nymphOnAdult, adultOnNymph);
            Assert.Greater(elderOnAdult, SpeciesCombatTuning.DragonflyAdultDamage);

            BugStrikeResult bully = PvpFixtures.Strike(adult, nymph);
            Assert.AreEqual(StrikeOutcome.Hit, bully.Outcome);
            Assert.Greater(bully.DefenderVitality, 0f);
            Assert.AreEqual(adultOnNymph, bully.Damage, 0.001f);

            float smallEscape = PvpStrikeRules.EscapeChance(config, adult, nymph);
            float evenEscape = PvpStrikeRules.EscapeChance(config, adult, PvpFixtures.Dragonfly(4));
            Assert.AreEqual(config.BaseEscapeChance, evenEscape, 0.0001f);
            Assert.Greater(smallEscape, evenEscape);
            Assert.LessOrEqual(smallEscape, config.MaxEscapeChance);

            Assert.AreEqual(StrikeOutcome.Escaped, PvpFixtures.Strike(adult, nymph, 1f, 0f).Outcome);
            Assert.AreEqual(StrikeOutcome.Hit, PvpFixtures.Strike(adult, nymph, 1f, smallEscape).Outcome);
            Assert.AreEqual(StrikeOutcome.Escaped, PvpFixtures.Strike(adult, PvpFixtures.Dragonfly(5), 1f, 0f).Outcome);
            Assert.AreEqual(StrikeOutcome.Hit, PvpFixtures.Strike(adult, PvpFixtures.Dragonfly(6), 1f, evenEscape).Outcome);
        }

        [Test]
        public void SizeRatioClampsSoAWildInstarCannotOneShotPastTheCap()
        {
            StageCombatTuning nymph = new StageCombatTuning(
                LifeStageId.Nymph, 70f, 18f, 0.85f, 1.75f, 1f);
            StageCombatTuning adult = new StageCombatTuning(
                LifeStageId.Adult, 100f, 10f, 0.7f, 3f, 20f);
            SpeciesCombatTuning dragonfly = new SpeciesCombatTuning(
                SpeciesId.Dragonfly,
                true,
                new[] { nymph, adult },
                PreyCounterplayTuning.CreateDefault(SpeciesId.Dragonfly));
            PvpCombatConfig config = PvpFixtures.Config.WithTuning(dragonfly);

            BugCombatant big = BugCombatant.Hatch(1, 0, SpeciesId.Dragonfly, LifeStageId.Adult, true, config)
                .WithSpawnProtection(0f);
            BugCombatant small = BugCombatant.Hatch(2, 0, SpeciesId.Dragonfly, LifeStageId.Nymph, true, config)
                .WithSpawnProtection(0f);

            BugStrikeResult crushed = PvpStrikeRules.Resolve(big, small, 1f, 1f, config);
            Assert.AreEqual(22.5f, crushed.Damage, 0.001f);
            Assert.AreEqual(StrikeOutcome.Hit, crushed.Outcome);

            BugStrikeResult chip = PvpStrikeRules.Resolve(small, big, 1f, 1f, config);
            Assert.AreEqual(7.2f, chip.Damage, 0.001f);
        }

        [Test]
        public void SameSpeciesMantisAndMothFightsStayIllegal()
        {
            Assert.IsTrue(PvpStrikeRules.IsLegalMatchup(SpeciesId.Dragonfly, SpeciesId.Dragonfly, PvpFixtures.Config));
            Assert.IsFalse(PvpStrikeRules.IsLegalMatchup(SpeciesId.Moth, SpeciesId.Moth, PvpFixtures.Config));
            Assert.IsFalse(PvpStrikeRules.IsLegalMatchup(SpeciesId.PrayingMantis, SpeciesId.PrayingMantis, PvpFixtures.Config));
            Assert.IsTrue(PvpStrikeRules.IsLegalMatchup(SpeciesId.Dragonfly, SpeciesId.Moth, PvpFixtures.Config));
            Assert.IsFalse(PvpStrikeRules.IsLegalMatchup(SpeciesId.Dragonfly, SpeciesId.PrayingMantis, PvpFixtures.Config));
        }
    }
}
