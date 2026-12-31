using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class PartEffectRulesTests
    {
        [Test]
        public void LightFollowsTheDuskOfTheDayCycle()
        {
            Assert.AreEqual(PartCondition.Daylight | PartCondition.Sunlight, PartConditions.FromLight(0f));
            Assert.AreEqual(PartCondition.Daylight, PartConditions.FromLight(0.3f));
            Assert.AreEqual(PartCondition.Dusk, PartConditions.FromLight(0.5f));
            Assert.AreEqual(PartCondition.Dusk, PartConditions.FromLight(1f));
            Assert.AreEqual(PartCondition.Daylight | PartCondition.Sunlight, PartConditions.FromLight(float.NaN));
        }

        [Test]
        public void MotionMarksStillSlowFastAndDarting()
        {
            Assert.AreEqual(PartCondition.Still | PartCondition.Slow, PartConditions.FromMotion(0f, false, false));
            Assert.AreEqual(PartCondition.Slow, PartConditions.FromMotion(1.5f, false, false));
            Assert.AreEqual(PartCondition.None, PartConditions.FromMotion(5f, false, false), "a moth's cruise is neither slow nor fast");
            Assert.AreEqual(PartCondition.FlyingFast, PartConditions.FromMotion(9f, false, false), "a dragonfly's cruise is fast");
            Assert.AreEqual(PartCondition.Darting | PartCondition.FlyingFast, PartConditions.FromMotion(0f, true, false));
            Assert.AreEqual(PartCondition.InReeds | PartCondition.Still | PartCondition.Slow, PartConditions.FromMotion(0.1f, false, true));
            Assert.AreEqual(PartCondition.None, PartConditions.FromMotion(float.NaN, false, false));
        }

        [Test]
        public void SituationalCamouflageAppliesOnlyInItsSituation()
        {
            // Lichen Shell: -20% Visibility while still, nothing while moving.
            PartBuild build = Build(SpeciesId.PrayingMantis, "ma_lichen_shell");
            PartCondition still = PartConditions.FromMotion(0f, false, false);
            PartCondition moving = PartConditions.FromMotion(9f, false, false);
            Assert.Less(build.StatMultiplier(Stat.Visibility, still), build.StatMultiplier(Stat.Visibility, moving));
        }

        [Test]
        public void WeightSlowsFlightByHalfItsShare()
        {
            Assert.AreEqual(1f, PartsEvolutionRules.WeightSpeedScale(1f));
            Assert.AreEqual(1f, PartsEvolutionRules.WeightSpeedScale(0.9f), "lighter than base never speeds you up");
            Assert.AreEqual(0.95f, PartsEvolutionRules.WeightSpeedScale(1.1f), 1e-5f);
            Assert.AreEqual(PartsEvolutionRules.MinStatMultiplier, PartsEvolutionRules.WeightSpeedScale(50f), 1e-5f);
            Assert.AreEqual(1f, PartsEvolutionRules.WeightSpeedScale(float.NaN));

            // Crushing Mandibles carry +8% weight: about 4% slower flight.
            PartBuild heavy = Build(SpeciesId.PrayingMantis, "ma_crushing_mandibles");
            float scale = PartsEvolutionRules.WeightSpeedScale(heavy.StatMultiplier(Stat.Weight));
            Assert.Less(scale, 1f);
            Assert.Greater(scale, 0.9f);
        }

        [Test]
        public void ShimmerAndEyespotPartsMakeBirdsHesitateLessOnAForeignBody()
        {
            Assert.AreEqual(0.3f, Build(SpeciesId.Dragonfly, "df_iridescent_veins").AbilitySeconds(PartAbility.BirdHesitation), 1e-5f);
            Assert.AreEqual(0.5f * PartsEvolutionRules.ForeignAbilityStrength,
                Build(SpeciesId.Dragonfly, "mo_luna_eyespots").AbilitySeconds(PartAbility.BirdHesitation), 1e-5f);
            Assert.AreEqual(0f, PartsEvolutionService.DefaultBuild(SpeciesId.Dragonfly).AbilitySeconds(PartAbility.BirdHesitation));
        }

        private static PartBuild Build(SpeciesId species, params string[] ids)
        {
            PartBuildResult result = ArenaMatch.NormalizedBuild(species, ids);
            Assert.IsTrue(result.IsValid);
            return result.Build;
        }
    }
}
