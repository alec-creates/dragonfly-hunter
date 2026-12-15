using System;
using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class PartsEvolutionServiceTests
    {
        private AccountProgressionData account;
        private PartsEvolutionService parts;

        [SetUp]
        public void SetUp()
        {
            account = new AccountProgressionData();
            parts = new PartsEvolutionService(account);
        }

        private void MaxOut(SpeciesId species) =>
            parts.RecordFinishedLife(species, PartsEvolutionRules.XpToReach(PartsEvolutionRules.MaxLevel), EvolutionXpSource.Marsh);

        [Test]
        public void ANewAccount_IsLevelOneWithNothingUnlocked()
        {
            Assert.AreEqual(0, parts.XpFor(SpeciesId.Dragonfly));
            Assert.AreEqual(1, parts.LevelFor(SpeciesId.Dragonfly));
            Assert.IsEmpty(account.UnlockedPartIds);
            Assert.IsTrue(parts.CanUse(SpeciesId.Dragonfly, PartCatalog.GetDefault(SpeciesId.Dragonfly, PartSlot.Wings)));
            Assert.IsFalse(parts.CanUse(SpeciesId.Dragonfly, PartCatalog.GetDefault(SpeciesId.Moth, PartSlot.Wings)));
        }

        [Test]
        public void AFinishedLife_BanksEcoPointsAsXp_AndUnlocksPartsUpToTheLevel()
        {
            var unlocked = new List<string>();
            PartsEvolutionReward reward = parts.RecordFinishedLife(SpeciesId.Dragonfly, 60, EvolutionXpSource.Marsh, unlocked);

            Assert.AreEqual(60, reward.XpGained);
            Assert.AreEqual(1, reward.PreviousLevel);
            Assert.AreEqual(2, reward.Level);
            Assert.IsTrue(reward.LeveledUp);
            CollectionAssert.Contains(unlocked, "df_speedy_wings");
            CollectionAssert.Contains(unlocked, "df_hawk_eyes");
            CollectionAssert.Contains(unlocked, "df_clear_wings");
            CollectionAssert.DoesNotContain(unlocked, "df_razor_wings");
            CollectionAssert.DoesNotContain(unlocked, "mo_soft_eyes");
            Assert.AreEqual(unlocked.Count, reward.PartsUnlocked);
            CollectionAssert.AreEquivalent(unlocked, account.UnlockedPartIds);
            Assert.AreEqual(1, parts.LevelFor(SpeciesId.Moth));
        }

        [Test]
        public void XpAccumulates_AndUnlocksAreNotRepeated()
        {
            parts.RecordFinishedLife(SpeciesId.Moth, 50, EvolutionXpSource.Marsh);
            int afterFirst = account.UnlockedPartIds.Count;
            PartsEvolutionReward second = parts.RecordFinishedLife(SpeciesId.Moth, 9, EvolutionXpSource.Marsh);
            PartsEvolutionReward third = parts.RecordFinishedLife(SpeciesId.Moth, 1, EvolutionXpSource.Marsh);

            Assert.AreEqual(PartCatalog.SlotCount, afterFirst);
            Assert.AreEqual(0, second.PartsUnlocked);
            Assert.AreEqual(60, parts.XpFor(SpeciesId.Moth));
            Assert.AreEqual(2, third.Level);
            Assert.AreEqual(2, third.PartsUnlocked);
            Assert.IsTrue(parts.IsPartUnlocked("mo_night_vision_eyes"));
            Assert.IsTrue(parts.IsPartUnlocked("mo_silent_wings"));
            CollectionAssert.AllItemsAreUnique(account.UnlockedPartIds);
        }

        [Test]
        public void ArenaLives_GrantNoXpOrUnlocks()
        {
            parts.RecordFinishedLife(SpeciesId.Dragonfly, 30, EvolutionXpSource.Marsh);
            int unlockedBefore = account.UnlockedPartIds.Count;

            PartsEvolutionReward reward = parts.RecordFinishedLife(SpeciesId.Dragonfly, 500, EvolutionXpSource.Arena);

            Assert.AreEqual(0, reward.XpGained);
            Assert.AreEqual(30, reward.XpTotal);
            Assert.AreEqual(1, reward.Level);
            Assert.IsFalse(reward.LeveledUp);
            Assert.AreEqual(30, parts.XpFor(SpeciesId.Dragonfly));
            Assert.AreEqual(unlockedBefore, account.UnlockedPartIds.Count);
            Assert.AreEqual(0, parts.RecordFinishedLife(SpeciesId.Moth, 500, EvolutionXpSource.Arena).XpGained);
            Assert.IsFalse(parts.IsPartUnlocked("mo_scaled_wings"));
        }

        [Test]
        public void NegativeOrHugeXp_IsClamped()
        {
            Assert.AreEqual(0, parts.RecordFinishedLife(SpeciesId.Dragonfly, -40, EvolutionXpSource.Marsh).XpGained);
            Assert.AreEqual(0, parts.XpFor(SpeciesId.Dragonfly));

            parts.RecordFinishedLife(SpeciesId.Dragonfly, int.MaxValue, EvolutionXpSource.Marsh);
            parts.RecordFinishedLife(SpeciesId.Dragonfly, int.MaxValue, EvolutionXpSource.Marsh);
            Assert.AreEqual(int.MaxValue, parts.XpFor(SpeciesId.Dragonfly));
            Assert.AreEqual(PartsEvolutionRules.MaxLevel, parts.LevelFor(SpeciesId.Dragonfly));
        }

        [Test]
        public void TheLifeRewardOverload_ReadsAwardedEcoPoints()
        {
            var reward = new LifeReward(8, 30, 38, 120, true);

            PartsEvolutionReward evolution = parts.RecordFinishedLife(SpeciesId.PrayingMantis, reward, EvolutionXpSource.Marsh);

            Assert.AreEqual(38, evolution.XpGained);
            Assert.AreEqual(38, parts.XpFor(SpeciesId.PrayingMantis));
        }

        [Test]
        public void AnUnknownSpecies_EarnsNothing()
        {
            PartsEvolutionReward reward = parts.RecordFinishedLife((SpeciesId)99, 50, EvolutionXpSource.Marsh);

            Assert.AreEqual(0, reward.XpGained);
            Assert.IsEmpty(account.SpeciesEvolution);
            Assert.Throws<ArgumentOutOfRangeException>(() => parts.Resolve((SpeciesId)99, null));
        }

        [Test]
        public void NoRequest_GivesTheDefaultBuild()
        {
            PartBuildResult result = parts.Resolve(SpeciesId.Moth, null);

            Assert.IsTrue(result.IsValid);
            foreach (PartSlot slot in Enum.GetValues(typeof(PartSlot)))
                Assert.AreSame(PartCatalog.GetDefault(SpeciesId.Moth, slot), result.Build.PartAt(slot));
            Assert.AreEqual(0, result.Build.TotalComplexity);
            Assert.AreEqual(0, result.Build.ForeignCount);
        }

        [Test]
        public void OnePartPerSlot_TheFirstRequestWins()
        {
            MaxOut(SpeciesId.Dragonfly);

            PartBuildResult result = parts.Resolve(SpeciesId.Dragonfly, new[] { "df_speedy_wings", "df_razor_wings" });

            Assert.AreEqual(1, result.Issues.Count);
            Assert.AreEqual(PartBuildIssueKind.SlotTaken, result.Issues[0].Kind);
            Assert.AreEqual("df_razor_wings", result.Issues[0].PartId);
            Assert.AreEqual("df_speedy_wings", result.Build.PartAt(PartSlot.Wings).Id);
        }

        [Test]
        public void ALockedOrUnknownPart_FallsBackToTheDefault()
        {
            PartBuildResult result = parts.Resolve(SpeciesId.Dragonfly, new[] { "df_speedy_wings", "removed_part" });

            Assert.AreEqual(2, result.Issues.Count);
            Assert.AreEqual(PartBuildIssueKind.Locked, result.Issues[0].Kind);
            Assert.AreEqual(PartBuildIssueKind.UnknownPart, result.Issues[1].Kind);
            Assert.AreEqual("df_clear_wings", result.Build.PartAt(PartSlot.Wings).Id);
        }

        [Test]
        public void UnlockLevel_GatesTheSpeciesOwnParts()
        {
            parts.RecordFinishedLife(SpeciesId.Dragonfly, 159, EvolutionXpSource.Marsh);
            Assert.IsTrue(parts.Resolve(SpeciesId.Dragonfly, new[] { "df_razor_wings" }).HasIssue(PartBuildIssueKind.Locked));

            parts.RecordFinishedLife(SpeciesId.Dragonfly, 1, EvolutionXpSource.Marsh);
            Assert.IsTrue(parts.Resolve(SpeciesId.Dragonfly, new[] { "df_razor_wings" }).IsValid);
        }

        [Test]
        public void ForeignDefaults_UnlockAfterTheirSpeciesFinishesALife()
        {
            Assert.IsTrue(parts.Resolve(SpeciesId.Dragonfly, new[] { "mo_scaled_wings" }).HasIssue(PartBuildIssueKind.Locked));

            parts.RecordFinishedLife(SpeciesId.Moth, 0, EvolutionXpSource.Marsh);
            PartBuildResult result = parts.Resolve(SpeciesId.Dragonfly, new[] { "mo_scaled_wings" });

            Assert.IsTrue(result.IsValid);
            Assert.AreEqual(1, result.Build.ForeignCount);
        }

        [Test]
        public void AtMostTwoForeignParts()
        {
            MaxOut(SpeciesId.Moth);
            MaxOut(SpeciesId.PrayingMantis);

            PartBuildResult result = parts.Resolve(SpeciesId.Dragonfly,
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
            MaxOut(SpeciesId.Dragonfly);

            PartBuildResult result = parts.Resolve(SpeciesId.Dragonfly,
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
            MaxOut(SpeciesId.Dragonfly);
            MaxOut(SpeciesId.PrayingMantis);

            PartBuildResult dragonfly = parts.Resolve(SpeciesId.Dragonfly, new[] { "ma_raptorial_forelegs", "df_razor_wings" });
            PartBuildResult mantis = parts.Resolve(SpeciesId.PrayingMantis, new[] { "ma_raptorial_forelegs", "df_razor_wings" });

            Assert.IsTrue(dragonfly.HasIssue(PartBuildIssueKind.OverComplexity));
            Assert.AreEqual(4, dragonfly.Build.TotalComplexity);
            Assert.IsTrue(mantis.IsValid);
            Assert.AreEqual(6, mantis.Build.TotalComplexity);
        }

        [Test]
        public void ForeignSignatureAbilities_WorkAtReducedStrength()
        {
            MaxOut(SpeciesId.PrayingMantis);

            PartBuild hybrid = parts.Resolve(SpeciesId.Dragonfly, new[] { "ma_raptorial_forelegs" }).Build;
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
            MaxOut(SpeciesId.Dragonfly);
            float speciesFly = SpeciesCatalog.Get(SpeciesId.Dragonfly).BonusFor(Stat.FlySpeed);

            PartBuild defaults = PartsEvolutionService.DefaultBuild(SpeciesId.Dragonfly);
            PartBuild speedy = parts.Resolve(SpeciesId.Dragonfly, new[] { "df_speedy_wings" }).Build;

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
            MaxOut(SpeciesId.Moth);

            PartBuild defaults = PartsEvolutionService.DefaultBuild(SpeciesId.Dragonfly);
            PartBuild nightHunter = parts.Resolve(SpeciesId.Dragonfly, new[] { "mo_night_vision_eyes", "mo_pollen_abdomen" }).Build;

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

        [Test]
        public void Loadouts_LiveOnTheLineageAndRecheckOnLoad()
        {
            var lineage = new LineageData();
            Assert.IsTrue(parts.LoadLoadout(lineage, SpeciesId.PrayingMantis).IsValid);

            MaxOut(SpeciesId.PrayingMantis);
            PartBuild build = parts.Resolve(SpeciesId.PrayingMantis, new[] { "ma_gliding_wings", "ma_swivel_head" }).Build;
            PartsEvolutionService.SaveLoadout(lineage, build);

            PartBuildResult loaded = new PartsEvolutionService(account).LoadLoadout(lineage, SpeciesId.PrayingMantis);
            Assert.IsTrue(loaded.IsValid);
            Assert.AreEqual("ma_gliding_wings", loaded.Build.PartAt(PartSlot.Wings).Id);
            Assert.AreEqual("ma_swivel_head", loaded.Build.PartAt(PartSlot.Eyes).Id);
            Assert.AreEqual(PartCatalog.SlotCount, lineage.PartLoadouts[0].PartIds.Count);

            lineage.PartLoadouts[0].PartIds[(int)PartSlot.Wings] = "retired_wings";
            PartBuildResult stale = parts.LoadLoadout(lineage, SpeciesId.PrayingMantis);
            Assert.IsTrue(stale.HasIssue(PartBuildIssueKind.UnknownPart));
            Assert.AreEqual("ma_folded_wings", stale.Build.PartAt(PartSlot.Wings).Id);
            Assert.AreEqual("ma_swivel_head", stale.Build.PartAt(PartSlot.Eyes).Id);
            Assert.IsTrue(parts.LoadLoadout(new LineageData(), SpeciesId.PrayingMantis).IsValid);
        }

        [Test]
        public void FirstTimeMilestones_AddABonusOnce()
        {
            var met = new[] { SpeciesCatalog.MothLarvaFed, SpeciesCatalog.MothFoundRareBloom };
            PartsEvolutionReward first = parts.RecordFinishedLife(SpeciesId.Moth, 20, EvolutionXpSource.Marsh, null, met);

            Assert.AreEqual(2 * PartsEvolutionRules.MilestoneXpBonus, first.MilestoneXp);
            Assert.AreEqual(20 + first.MilestoneXp, first.XpGained);
            Assert.AreEqual(first.XpGained, parts.XpFor(SpeciesId.Moth));
            Assert.IsTrue(parts.IsMilestoneReached(SpeciesCatalog.MothFoundRareBloom));

            PartsEvolutionReward again = parts.RecordFinishedLife(SpeciesId.Moth, 20, EvolutionXpSource.Marsh, null,
                new[] { SpeciesCatalog.MothFoundRareBloom, SpeciesCatalog.MothHostPlant });
            Assert.AreEqual(PartsEvolutionRules.MilestoneXpBonus, again.MilestoneXp);
            Assert.AreEqual(3, account.ReachedMilestoneIds.Count);
        }

        [Test]
        public void MilestoneBonus_CanTipALevel_AndUnlockItsParts()
        {
            var unlocked = new List<string>();
            PartsEvolutionReward reward = parts.RecordFinishedLife(SpeciesId.Moth, 55, EvolutionXpSource.Marsh, unlocked,
                new[] { SpeciesCatalog.MothEvadedPredator });

            Assert.AreEqual(2, reward.Level);
            CollectionAssert.Contains(unlocked, "mo_night_vision_eyes");
        }

        [Test]
        public void Milestones_MustBelongToTheSpecies_AndArenaMarksNone()
        {
            PartsEvolutionReward wrong = parts.RecordFinishedLife(SpeciesId.Dragonfly, 0, EvolutionXpSource.Marsh, null,
                new[] { SpeciesCatalog.MothLarvaFed, "not_a_milestone", null });
            Assert.AreEqual(0, wrong.MilestoneXp);

            PartsEvolutionReward arena = parts.RecordFinishedLife(SpeciesId.Dragonfly, 30, EvolutionXpSource.Arena, null,
                new[] { SpeciesCatalog.DragonflyFirstHunt });
            Assert.AreEqual(0, arena.XpGained);
            Assert.IsFalse(parts.IsMilestoneReached(SpeciesCatalog.DragonflyFirstHunt));
        }

        [Test]
        public void OldSavesWithoutMilestones_LoadAnEmptyList()
        {
            var old = new AccountProgressionData { ReachedMilestoneIds = null };
            var service = new PartsEvolutionService(old);
            Assert.IsNotNull(old.ReachedMilestoneIds);
            Assert.IsFalse(service.IsMilestoneReached(SpeciesCatalog.DragonflyFirstHunt));
        }
    }
}
