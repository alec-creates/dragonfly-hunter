using System;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class PartsEvolutionServiceTests
    {
        [Test]
        public void AnUnknownSpecies_IsRefused()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => PartsEvolutionService.Resolve((SpeciesId)99, null));
            Assert.Throws<ArgumentOutOfRangeException>(() => PartsEvolutionService.DefaultBuild((SpeciesId)99));
        }

        [Test]
        public void NoRequest_GivesTheDefaultBuild()
        {
            PartBuildResult result = PartsEvolutionService.Resolve(SpeciesId.Moth, null);

            Assert.IsTrue(result.IsValid);
            foreach (PartSlot slot in Enum.GetValues(typeof(PartSlot)))
                Assert.AreSame(PartCatalog.GetDefault(SpeciesId.Moth, slot), result.Build.PartAt(slot));
            Assert.AreEqual(0, result.Build.TotalComplexity);
            Assert.AreEqual(0, result.Build.ForeignCount);
        }

        [Test]
        public void OnePartPerSlot_TheFirstRequestWins()
        {
            PartBuildResult result = PartsEvolutionService.Resolve(SpeciesId.Dragonfly, new[] { "df_speedy_wings", "df_razor_wings" });

            Assert.AreEqual(1, result.Issues.Count);
            Assert.AreEqual(PartBuildIssueKind.SlotTaken, result.Issues[0].Kind);
            Assert.AreEqual("df_razor_wings", result.Issues[0].PartId);
            Assert.AreEqual("df_speedy_wings", result.Build.PartAt(PartSlot.Wings).Id);
        }

        [Test]
        public void AnUnknownPart_FallsBackToTheDefault()
        {
            PartBuildResult result = PartsEvolutionService.Resolve(SpeciesId.Dragonfly, new[] { "df_speedy_wings", "removed_part" });

            Assert.AreEqual(1, result.Issues.Count);
            Assert.AreEqual(PartBuildIssueKind.UnknownPart, result.Issues[0].Kind);
            Assert.AreEqual("df_speedy_wings", result.Build.PartAt(PartSlot.Wings).Id);
            Assert.AreSame(PartCatalog.GetDefault(SpeciesId.Dragonfly, PartSlot.Mouth), result.Build.PartAt(PartSlot.Mouth));
        }

        [Test]
        public void AtMostTwoForeignParts()
        {
            PartBuildResult result = PartsEvolutionService.Resolve(SpeciesId.Dragonfly,
                new[] { "mo_night_vision_eyes", "mo_silent_wings", "ma_lichen_shell" });

            Assert.AreEqual(1, result.Issues.Count);
            Assert.AreEqual(PartBuildIssueKind.TooManyForeign, result.Issues[0].Kind);
            Assert.AreEqual("ma_lichen_shell", result.Issues[0].PartId);
            Assert.AreEqual(PartsEvolutionRules.MaxForeignParts, result.Build.ForeignCount);
            Assert.AreEqual("df_blue_sheen", result.Build.PartAt(PartSlot.Coloration).Id);
        }

        [Test]
        public void ComplexityBudget_IsSix_AndLaterPartsCanStillFit()
        {
            PartBuildResult result = PartsEvolutionService.Resolve(SpeciesId.Dragonfly,
                new[] { "df_razor_wings", "df_gripping_legs", "df_snapping_jaws", "df_hawk_eyes" });

            Assert.AreEqual(1, result.Issues.Count);
            Assert.AreEqual(PartBuildIssueKind.OverComplexity, result.Issues[0].Kind);
            Assert.AreEqual("df_snapping_jaws", result.Issues[0].PartId);
            Assert.AreEqual(PartsEvolutionRules.ComplexityBudget, result.Build.TotalComplexity);
            Assert.AreEqual("df_hawk_eyes", result.Build.PartAt(PartSlot.Eyes).Id);
            Assert.AreEqual("df_hunter_jaws", result.Build.PartAt(PartSlot.Mouth).Id);
        }

        [Test]
        public void HeavyForeignParts_UseTheirSurchargeAgainstTheBudget()
        {
            PartBuildResult dragonfly = PartsEvolutionService.Resolve(SpeciesId.Dragonfly, new[] { "ma_raptorial_forelegs", "df_razor_wings" });
            PartBuildResult mantis = PartsEvolutionService.Resolve(SpeciesId.PrayingMantis, new[] { "ma_raptorial_forelegs", "df_razor_wings" });

            Assert.IsTrue(dragonfly.HasIssue(PartBuildIssueKind.OverComplexity));
            Assert.AreEqual(4, dragonfly.Build.TotalComplexity);
            Assert.IsTrue(mantis.IsValid);
            Assert.AreEqual(6, mantis.Build.TotalComplexity);
        }

        [Test]
        public void ForeignSignatureAbilities_WorkAtReducedStrength()
        {
            PartBuild hybrid = PartsEvolutionService.Resolve(SpeciesId.Dragonfly, new[] { "ma_raptorial_forelegs" }).Build;
            PartBuild mantis = PartsEvolutionService.DefaultBuild(SpeciesId.PrayingMantis);

            Assert.AreEqual(PartsEvolutionRules.ForeignAbilityStrength, hybrid.AbilityStrength(PartAbility.Grab), 1e-6f);
            Assert.AreEqual(0.75f, hybrid.AbilitySeconds(PartAbility.Grab), 1e-6f);
            Assert.AreEqual(1f, mantis.AbilityStrength(PartAbility.Grab), 1e-6f);
            Assert.AreEqual(0.5f, mantis.AbilitySeconds(PartAbility.Grab), 1e-6f);
            Assert.AreEqual(0f, hybrid.AbilityStrength(PartAbility.ScaleDust), 1e-6f);
        }

        [Test]
        public void Stats_StackOnTheSpeciesBase()
        {
            float speciesFly = SpeciesCatalog.Get(SpeciesId.Dragonfly).BonusFor(Stat.FlySpeed);

            PartBuild defaults = PartsEvolutionService.DefaultBuild(SpeciesId.Dragonfly);
            PartBuild speedy = PartsEvolutionService.Resolve(SpeciesId.Dragonfly, new[] { "df_speedy_wings" }).Build;

            Assert.AreEqual(1f + speciesFly + 0.06f - 0.02f, defaults.StatMultiplier(Stat.FlySpeed), 1e-5f);
            Assert.AreEqual(1f + speciesFly + 0.18f - 0.02f, speedy.StatMultiplier(Stat.FlySpeed), 1e-5f);
            Assert.AreEqual(1f + 0.20f + 0.05f, speedy.StatMultiplier(Stat.HungerDrain), 1e-5f);
            Assert.AreEqual(1f, defaults.StatMultiplier(Stat.FishSight), 1e-5f);
            Assert.AreEqual(0.90f, defaults.StatMultiplier(Stat.FishSight, PartCondition.OverWater), 1e-5f);
        }

        [Test]
        public void Stats_NeverDropBelowTheTwentyPercentFloor()
        {
            Assert.AreEqual(0.2f, PartsEvolutionRules.Multiplier(-0.95f), 1e-6f);
            Assert.AreEqual(0.2f, PartsEvolutionRules.Multiplier(-5f), 1e-6f);
            Assert.AreEqual(1.3f, PartsEvolutionRules.Multiplier(0.3f), 1e-6f);
            Assert.AreEqual(AccountProgressionService.MinStatMultiplier, PartsEvolutionRules.Multiplier(-1f), 1e-6f);
        }

        [Test]
        public void AbilitiesDrawbacksAndEggs_ComeFromTheEquippedParts()
        {
            PartBuild defaults = PartsEvolutionService.DefaultBuild(SpeciesId.Dragonfly);
            PartBuild nightHunter = PartsEvolutionService.Resolve(SpeciesId.Dragonfly, new[] { "mo_night_vision_eyes", "mo_pollen_abdomen" }).Build;

            Assert.IsTrue(defaults.HasDrawback(PartDrawback.NoDarkVision));
            Assert.IsFalse(defaults.HasAbility(PartAbility.NightVision));
            Assert.IsFalse(nightHunter.HasDrawback(PartDrawback.NoDarkVision));
            Assert.IsTrue(nightHunter.HasAbility(PartAbility.NightVision));
            Assert.IsTrue(nightHunter.HasAbility(PartAbility.Hover));
            Assert.IsFalse(nightHunter.HasAbility(PartAbility.None));
            Assert.AreEqual(1, nightHunter.ExtraEggs);
            Assert.AreEqual(1, PartsEvolutionService.DefaultBuild(SpeciesId.PrayingMantis).ExtraEggs);
            Assert.AreEqual(0, defaults.ExtraEggs);
        }

    }
}
