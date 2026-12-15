using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    /// <summary>
    /// Hawk Eyes' downside from docs/design/parts-evolution.md: -5% AimAssist on common prey and +5% Visibility, which
    /// gameplay applies through <see cref="PartCondition.CommonPrey"/> and <see cref="PartsEvolutionRules.SpotRange"/>.
    /// </summary>
    public class HawkEyesTradeOffTests
    {
        private const float Tolerance = 0.0001f;
        private const PartCondition Day = PartCondition.Daylight | PartCondition.Sunlight;

        private static PartBuild Defaults => PartsEvolutionService.DefaultBuild(SpeciesId.Dragonfly);

        private static PartBuild WithHawkEyes(SpeciesId species = SpeciesId.Dragonfly) =>
            ArenaMatch.BuildFromIds(species, new[] { "df_hawk_eyes" });

        [Test]
        public void HawkEyes_SitInTheEyeSlot_AndGrantTheRarePreyIndicator()
        {
            PartBuild build = WithHawkEyes();
            Assert.AreEqual("df_hawk_eyes", build.PartAt(PartSlot.Eyes).Id);
            Assert.IsTrue(build.HasAbility(PartAbility.RarePreyIndicator));
        }

        [TestCase(PartCondition.None)]
        [TestCase(Day)]
        [TestCase(PartCondition.Dusk)]
        public void HawkEyes_CutAimAssistOnCommonPrey(PartCondition world)
        {
            PartCondition common = world | PartCondition.CommonPrey;
            float drop = WithHawkEyes().PartBonusFor(Stat.AimAssist, common) - Defaults.PartBonusFor(Stat.AimAssist, common);
            Assert.AreEqual(-0.05f, drop, Tolerance);
            Assert.Less(WithHawkEyes().StatMultiplier(Stat.AimAssist, common), Defaults.StatMultiplier(Stat.AimAssist, common));
        }

        [TestCase(PartCondition.None)]
        [TestCase(Day)]
        [TestCase(PartCondition.Dusk)]
        public void HawkEyes_LeaveAimAssistAloneOnRarePrey(PartCondition world)
        {
            Assert.AreEqual(Defaults.StatMultiplier(Stat.AimAssist, world), WithHawkEyes().StatMultiplier(Stat.AimAssist, world), Tolerance);
        }

        [TestCase(PartCondition.None)]
        [TestCase(Day)]
        [TestCase(PartCondition.Dusk)]
        [TestCase(PartCondition.CommonPrey)]
        public void HawkEyes_AddFivePercentVisibility_InEverySituation(PartCondition state)
        {
            float extra = WithHawkEyes().PartBonusFor(Stat.Visibility, state) - Defaults.PartBonusFor(Stat.Visibility, state);
            Assert.AreEqual(0.05f, extra, Tolerance);
        }

        [Test]
        public void DefaultCompoundEyes_HaveNoCommonPreyPenalty()
        {
            Assert.AreEqual(Defaults.PartBonusFor(Stat.AimAssist), Defaults.PartBonusFor(Stat.AimAssist, PartCondition.CommonPrey), Tolerance);
        }

        [Test]
        public void HawkEyes_KeepTheirTradeOffOnAForeignBody()
        {
            PartBuild moth = WithHawkEyes(SpeciesId.Moth);
            PartBuild mothDefaults = PartsEvolutionService.DefaultBuild(SpeciesId.Moth);
            Assert.AreEqual(-0.05f,
                moth.PartBonusFor(Stat.AimAssist, PartCondition.CommonPrey) - mothDefaults.PartBonusFor(Stat.AimAssist, PartCondition.CommonPrey),
                Tolerance);
            Assert.AreEqual(0.05f, moth.PartBonusFor(Stat.Visibility) - mothDefaults.PartBonusFor(Stat.Visibility), Tolerance);
        }

        [Test]
        public void SpotRange_GrowsWithVisibility()
        {
            float visibility = WithHawkEyes().StatMultiplier(Stat.Visibility, PartCondition.Dusk);
            Assert.AreEqual(1.05f, visibility, Tolerance);
            Assert.AreEqual(1.05f, PartsEvolutionRules.SpotRange(1f, visibility), Tolerance);
            Assert.AreEqual(0.84f, PartsEvolutionRules.SpotRange(0.8f, visibility), Tolerance);
        }

        [Test]
        public void SpotRange_NeverDropsBelowTheStatFloor()
        {
            Assert.AreEqual(AccountProgressionService.MinStatMultiplier, PartsEvolutionRules.SpotRange(0.3f, 0.3f), Tolerance);
        }
    }
}
