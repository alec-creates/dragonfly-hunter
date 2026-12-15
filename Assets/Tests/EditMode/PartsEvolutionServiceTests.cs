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

        private void MaxOut(SpeciesId species) => parts.RecordFinishedLife(species, PartsEvolutionRules.XpToReach(PartsEvolutionRules.MaxLevel));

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
            PartsEvolutionReward reward = parts.RecordFinishedLife(SpeciesId.Dragonfly, PartsEvolutionRules.XpToReach(2), unlocked);

            Assert.AreEqual(PartsEvolutionRules.XpToReach(2), reward.XpGained);
            Assert.AreEqual(1, reward.PreviousLevel);
            Assert.AreEqual(2, reward.Level);
            Assert.IsTrue(reward.LeveledUp);
            Assert.AreEqual(2, parts.LevelFor(SpeciesId.Dragonfly));
            CollectionAssert.Contains(unlocked, "df_night_ocelli");
            CollectionAssert.Contains(unlocked, "df_net_legs");
            CollectionAssert.Contains(unlocked, "df_glass_wings");
            CollectionAssert.DoesNotContain(unlocked, "df_hawker_wings");
            CollectionAssert.DoesNotContain(unlocked, "mo_dusk_eyes");
            Assert.AreEqual(unlocked.Count, reward.PartsUnlocked);
            CollectionAssert.AreEquivalent(unlocked, account.UnlockedPartIds);
            Assert.AreEqual(1, parts.LevelFor(SpeciesId.Moth));
        }

        [Test]
        public void XpAccumulates_AndUnlocksAreNotRepeated()
        {
            parts.RecordFinishedLife(SpeciesId.Moth, 15);
            int afterFirst = account.UnlockedPartIds.Count;
            PartsEvolutionReward second = parts.RecordFinishedLife(SpeciesId.Moth, 4);
            PartsEvolutionReward third = parts.RecordFinishedLife(SpeciesId.Moth, 1);

            Assert.AreEqual(0, second.PartsUnlocked);
            Assert.AreEqual(afterFirst, account.UnlockedPartIds.Count - third.PartsUnlocked);
            Assert.AreEqual(20, parts.XpFor(SpeciesId.Moth));
            Assert.AreEqual(2, third.Level);
            Assert.Greater(third.PartsUnlocked, 0);
            CollectionAssert.AllItemsAreUnique(account.UnlockedPartIds);
        }

        [Test]
        public void NegativeOrHugeXp_IsClamped()
        {
            Assert.AreEqual(0, parts.RecordFinishedLife(SpeciesId.Dragonfly, -40).XpGained);
            Assert.AreEqual(0, parts.XpFor(SpeciesId.Dragonfly));

            parts.RecordFinishedLife(SpeciesId.Dragonfly, int.MaxValue);
            parts.RecordFinishedLife(SpeciesId.Dragonfly, int.MaxValue);
            Assert.AreEqual(int.MaxValue, parts.XpFor(SpeciesId.Dragonfly));
            Assert.AreEqual(PartsEvolutionRules.MaxLevel, parts.LevelFor(SpeciesId.Dragonfly));
        }

        [Test]
        public void TheLifeRewardOverload_ReadsAwardedEcoPoints()
        {
            var reward = new LifeReward(8, 30, 38, 120, true);

            PartsEvolutionReward evolution = parts.RecordFinishedLife(SpeciesId.PrayingMantis, reward);

            Assert.AreEqual(38, evolution.XpGained);
            Assert.AreEqual(38, parts.XpFor(SpeciesId.PrayingMantis));
        }

        [Test]
        public void AnUnknownSpecies_EarnsNothing()
        {
            PartsEvolutionReward reward = parts.RecordFinishedLife((SpeciesId)99, 50);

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

            PartBuildResult result = parts.Resolve(SpeciesId.Dragonfly, new[] { "df_hawker_wings", "df_glass_wings" });

            Assert.IsFalse(result.IsValid);
            Assert.IsTrue(result.HasIssue(PartBuildIssueKind.SlotTaken));
            Assert.AreEqual("df_hawker_wings", result.Build.PartAt(PartSlot.Wings).Id);
        }

        [Test]
        public void APartThatDoesNotFit_FallsBackToTheDefault()
        {
            MaxOut(SpeciesId.Moth);

            PartBuildResult result = parts.Resolve(SpeciesId.Dragonfly, new[] { "mo_proboscis" });

            Assert.AreEqual(PartBuildIssueKind.DoesNotFit, result.Issues[0].Kind);
            Assert.AreEqual("mo_proboscis", result.Issues[0].PartId);
            Assert.AreEqual("df_hinged_labium", result.Build.PartAt(PartSlot.Mouthparts).Id);
        }

        [Test]
        public void ALockedOrUnknownPart_FallsBackToTheDefault()
        {
            PartBuildResult result = parts.Resolve(SpeciesId.Dragonfly, new[] { "df_hawker_wings", "removed_part" });

            Assert.AreEqual(2, result.Issues.Count);
            Assert.AreEqual(PartBuildIssueKind.Locked, result.Issues[0].Kind);
            Assert.AreEqual(PartBuildIssueKind.UnknownPart, result.Issues[1].Kind);
            Assert.AreEqual("df_glass_wings", result.Build.PartAt(PartSlot.Wings).Id);
        }

        [Test]
        public void UnlockLevel_GatesTheSpeciesOwnParts()
        {
            parts.RecordFinishedLife(SpeciesId.Dragonfly, PartsEvolutionRules.XpToReach(3) - 1);
            Assert.IsTrue(parts.Resolve(SpeciesId.Dragonfly, new[] { "df_hawker_wings" }).HasIssue(PartBuildIssueKind.Locked));

            parts.RecordFinishedLife(SpeciesId.Dragonfly, 1);
            Assert.IsTrue(parts.Resolve(SpeciesId.Dragonfly, new[] { "df_hawker_wings" }).IsValid);
        }

        [Test]
        public void ForeignDefaults_UnlockAfterTheirSpeciesFinishesALife()
        {
            Assert.IsTrue(parts.Resolve(SpeciesId.Dragonfly, new[] { "mo_scaled_wings" }).HasIssue(PartBuildIssueKind.Locked));

            parts.RecordFinishedLife(SpeciesId.Moth, 0);
            PartBuildResult result = parts.Resolve(SpeciesId.Dragonfly, new[] { "mo_scaled_wings" });

            Assert.IsTrue(result.IsValid);
            Assert.AreEqual(1, result.Build.ForeignCount);
        }

        [Test]
        public void AtMostTwoForeignParts()
        {
            MaxOut(SpeciesId.Moth);
            MaxOut(SpeciesId.PrayingMantis);

            PartBuildResult result = parts.Resolve(SpeciesId.Dragonfly, new[] { "mo_luna_eyes", "mo_comb_antennae", "ma_spiked_forelegs" });

            Assert.AreEqual(1, result.Issues.Count);
            Assert.AreEqual(PartBuildIssueKind.TooManyForeign, result.Issues[0].Kind);
            Assert.AreEqual("ma_spiked_forelegs", result.Issues[0].PartId);
            Assert.AreEqual(PartsEvolutionRules.MaxForeignParts, result.Build.ForeignCount);
            Assert.AreEqual("df_basket_legs", result.Build.PartAt(PartSlot.Legs).Id);
        }

        [Test]
        public void ComplexityBudget_IsSix_AndLaterPartsCanStillFit()
        {
            MaxOut(SpeciesId.Dragonfly);

            PartBuildResult result = parts.Resolve(SpeciesId.Dragonfly,
                new[] { "df_lance_labium", "df_hawker_wings", "df_night_ocelli", "df_net_legs" });

            Assert.AreEqual(1, result.Issues.Count);
            Assert.AreEqual(PartBuildIssueKind.OverComplexity, result.Issues[0].Kind);
            Assert.AreEqual("df_night_ocelli", result.Issues[0].PartId);
            Assert.AreEqual(PartsEvolutionRules.ComplexityBudget, result.Build.TotalComplexity);
            Assert.AreEqual("df_net_legs", result.Build.PartAt(PartSlot.Legs).Id);
            Assert.AreEqual("df_compound_eyes", result.Build.PartAt(PartSlot.Eyes).Id);
        }

        [Test]
        public void Stats_StackOnTheSpeciesBase()
        {
            MaxOut(SpeciesId.Dragonfly);
            SpeciesDefinition dragonfly = SpeciesCatalog.Get(SpeciesId.Dragonfly);

            PartBuild defaults = PartsEvolutionService.DefaultBuild(SpeciesId.Dragonfly);
            PartBuild hawker = parts.Resolve(SpeciesId.Dragonfly, new[] { "df_hawker_wings", "df_net_legs" }).Build;

            Assert.AreEqual(1f + dragonfly.BonusFor(Stat.FlySpeed) + 0.04f, defaults.StatMultiplier(Stat.FlySpeed), 1e-5f);
            Assert.AreEqual(1f + dragonfly.BonusFor(Stat.FlySpeed) + 0.12f - 0.04f, hawker.StatMultiplier(Stat.FlySpeed), 1e-5f);
            Assert.AreEqual(1f + 0.10f + 0.02f, hawker.StatMultiplier(Stat.HungerDrain), 1e-5f);
            Assert.AreEqual(0.12f - 0.04f, hawker.PartBonusFor(Stat.FlySpeed), 1e-5f);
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
        public void Abilities_ComeFromTheEquippedParts()
        {
            MaxOut(SpeciesId.Dragonfly);
            MaxOut(SpeciesId.Moth);

            PartBuild build = parts.Resolve(SpeciesId.Dragonfly, new[] { "df_night_ocelli", "mo_comb_antennae" }).Build;

            Assert.IsTrue(build.HasAbility(PartAbility.NightVision));
            Assert.IsTrue(build.HasAbility(PartAbility.RarePreyIndicator));
            Assert.IsFalse(build.HasAbility(PartAbility.DashDamage));
            Assert.IsFalse(build.HasAbility(PartAbility.None));
            Assert.AreEqual(PartAbility.None, PartsEvolutionService.DefaultBuild(SpeciesId.Dragonfly).Abilities);
        }

        [Test]
        public void Loadouts_RoundTripAndRecheckOnLoad()
        {
            Assert.IsTrue(parts.LoadLoadout(SpeciesId.PrayingMantis).IsValid);

            MaxOut(SpeciesId.PrayingMantis);
            PartBuild build = parts.Resolve(SpeciesId.PrayingMantis, new[] { "ma_leaf_wings", "ma_stalk_eyes" }).Build;
            parts.SaveLoadout(build);

            PartBuildResult loaded = new PartsEvolutionService(account).LoadLoadout(SpeciesId.PrayingMantis);
            Assert.IsTrue(loaded.IsValid);
            Assert.AreEqual("ma_leaf_wings", loaded.Build.PartAt(PartSlot.Wings).Id);
            Assert.AreEqual("ma_stalk_eyes", loaded.Build.PartAt(PartSlot.Eyes).Id);

            account.Loadouts[0].PartIds[(int)PartSlot.Wings] = "retired_wings";
            PartBuildResult stale = parts.LoadLoadout(SpeciesId.PrayingMantis);
            Assert.IsTrue(stale.HasIssue(PartBuildIssueKind.UnknownPart));
            Assert.AreEqual("ma_folded_wings", stale.Build.PartAt(PartSlot.Wings).Id);
            Assert.AreEqual("ma_stalk_eyes", stale.Build.PartAt(PartSlot.Eyes).Id);
        }
    }
}
