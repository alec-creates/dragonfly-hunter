using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class LoadoutCheckTests
    {
        // Indexed by SpeciesId: Dragonfly, Moth, PrayingMantis.
        private static UnlockClaim Claim(int dragonfly, int moth = 0, int mantis = 0) => new UnlockClaim(new[] { dragonfly, moth, mantis });

        private static LoadoutVerdict Check(UnlockClaim claim, params string[] ids) => LoadoutCheck.Check(SpeciesId.Dragonfly, ids, claim);

        [Test]
        public void AnHonestClaim_FromARealAccount_PassesClean()
        {
            var parts = new PartsEvolutionService(new AccountProgressionData());
            parts.RecordFinishedLife(SpeciesId.Dragonfly, PartsEvolutionRules.XpToReach(3), EvolutionXpSource.Marsh);
            parts.RecordFinishedLife(SpeciesId.Moth, PartsEvolutionRules.XpToReach(2), EvolutionXpSource.Marsh);
            string[] ids = { "mo_silent_wings", "df_hunter_jaws", "df_basket_legs", "df_hawk_eyes", "df_slender_abdomen", "mo_mottled_brown" };

            PartBuildResult local = parts.Resolve(SpeciesId.Dragonfly, ids);
            LoadoutVerdict verdict = LoadoutCheck.Check(SpeciesId.Dragonfly, ids, UnlockClaim.Parse(UnlockClaim.From(parts).Write()));

            Assert.IsTrue(local.IsValid);
            Assert.IsTrue(verdict.IsClean);
            Assert.IsFalse(verdict.IsRejected);
            Assert.AreEqual("", verdict.Describe("client 1"));
            Assert.AreEqual("mo_silent_wings", verdict.Build.PartAt(PartSlot.Wings).Id);
            Assert.AreEqual("df_hawk_eyes", verdict.Build.PartAt(PartSlot.Eyes).Id);
        }

        [Test]
        public void APartAboveTheClaimedLevel_IsStrippedAsLocked_WithAClearLogLine()
        {
            LoadoutVerdict verdict = Check(Claim(1), "df_razor_wings", "df_hawk_eyes");

            Assert.AreEqual(2, verdict.Issues.Count);
            Assert.IsTrue(verdict.HasIssue(PartBuildIssueKind.Locked));
            Assert.AreEqual("df_clear_wings", verdict.Build.PartAt(PartSlot.Wings).Id);
            Assert.AreEqual("df_compound_eyes", verdict.Build.PartAt(PartSlot.Eyes).Id);
            StringAssert.Contains("Loadout check: client 4 (Dragonfly) stripped 2 of 2 parts to defaults", verdict.Describe("client 4"));
            StringAssert.Contains("df_razor_wings Locked (needs Dragonfly Lv 3, claims Lv 1)", verdict.Describe("client 4"));
        }

        [Test]
        public void ForeignDefaults_StayLockedUntilThatSpeciesWasPlayed()
        {
            Assert.IsTrue(Check(Claim(1, 0), "mo_scaled_wings").HasIssue(PartBuildIssueKind.Locked));
            Assert.IsTrue(Check(Claim(1, 1), "mo_scaled_wings").IsClean);
        }

        [Test]
        public void OwnDefaults_AreAlwaysAllowed_EvenWithAnEmptyClaim()
        {
            Assert.IsTrue(Check(UnlockClaim.Parse(""), "df_clear_wings", "df_compound_eyes").IsClean);
        }

        [Test]
        public void TwoPartsInOneSlot_KeepTheFirst()
        {
            LoadoutVerdict verdict = Check(Claim(5, 5), "df_hawk_eyes", "mo_night_vision_eyes");

            Assert.AreEqual(1, verdict.Issues.Count);
            Assert.AreEqual(PartBuildIssueKind.SlotTaken, verdict.Issues[0].Kind);
            Assert.AreEqual("mo_night_vision_eyes", verdict.Issues[0].PartId);
            Assert.AreEqual("df_hawk_eyes", verdict.Build.PartAt(PartSlot.Eyes).Id);
            StringAssert.Contains("(second Eyes part)", verdict.Describe("client 2"));
        }

        [Test]
        public void TheSamePartTwice_IsNotStacked()
        {
            LoadoutVerdict verdict = Check(Claim(5), "df_fuel_abdomen", "df_fuel_abdomen");

            Assert.AreEqual(1, verdict.Issues.Count);
            Assert.AreEqual(PartBuildIssueKind.Duplicate, verdict.Issues[0].Kind);
            Assert.AreEqual("df_fuel_abdomen", verdict.Build.PartAt(PartSlot.Abdomen).Id);
            Assert.AreEqual(1, verdict.Build.TotalComplexity);
        }

        [Test]
        public void AThirdForeignPart_IsStripped()
        {
            LoadoutVerdict verdict = Check(Claim(1, 4), "mo_silent_wings", "mo_pollen_abdomen", "mo_bark_camo");

            Assert.AreEqual(1, verdict.Issues.Count);
            Assert.AreEqual(PartBuildIssueKind.TooManyForeign, verdict.Issues[0].Kind);
            Assert.AreEqual("mo_bark_camo", verdict.Issues[0].PartId);
            Assert.AreEqual(PartsEvolutionRules.MaxForeignParts, verdict.Build.ForeignCount);
            StringAssert.Contains("mo_bark_camo TooManyForeign (max 2)", verdict.Describe("client 3"));
        }

        [Test]
        public void PartsOverTheComplexityBudget_AreStripped()
        {
            LoadoutVerdict verdict = Check(Claim(5), "df_razor_wings", "df_gripping_legs", "df_snapping_jaws", "df_hawk_eyes");

            Assert.AreEqual(1, verdict.Issues.Count);
            Assert.AreEqual(PartBuildIssueKind.OverComplexity, verdict.Issues[0].Kind);
            Assert.AreEqual("df_snapping_jaws", verdict.Issues[0].PartId);
            Assert.AreEqual(PartsEvolutionRules.ComplexityBudget, verdict.Build.TotalComplexity);
            StringAssert.Contains("df_snapping_jaws OverComplexity (budget 6)", verdict.Describe("client 3"));
        }

        [Test]
        public void UnknownIds_AreStripped()
        {
            LoadoutVerdict verdict = Check(Claim(5), "df_laser_eyes", "");

            Assert.AreEqual(2, verdict.Issues.Count);
            Assert.AreEqual(PartBuildIssueKind.UnknownPart, verdict.Issues[0].Kind);
            StringAssert.Contains("(blank) UnknownPart", verdict.Describe("client 3"));
        }

        [Test]
        public void MoreIdsThanSlots_RejectsTheWholeLoadout()
        {
            LoadoutVerdict verdict = Check(Claim(5), "df_speedy_wings", "df_hunter_jaws", "df_basket_legs", "df_hawk_eyes",
                "df_fuel_abdomen", "df_blue_sheen", "df_razor_wings");

            Assert.IsTrue(verdict.IsRejected);
            Assert.IsTrue(verdict.HasIssue(PartBuildIssueKind.TooManyParts));
            Assert.AreEqual("df_clear_wings", verdict.Build.PartAt(PartSlot.Wings).Id);
            Assert.AreEqual(0, verdict.Build.TotalComplexity);
            StringAssert.Contains("rejected the whole loadout (7 parts for 6 slots)", verdict.Describe("client 5"));
        }

        [Test]
        public void NoRequest_GivesTheDefaults()
        {
            LoadoutVerdict verdict = LoadoutCheck.Check(SpeciesId.Moth, null, Claim(0, 1));
            Assert.IsTrue(verdict.IsClean);
            Assert.AreEqual("mo_scaled_wings", verdict.Build.PartAt(PartSlot.Wings).Id);
        }

        [Test]
        public void Claim_RoundTrips_AndReadsJunkAsNothing()
        {
            Assert.AreEqual("3,1,0", UnlockClaim.Parse(Claim(3, 1).Write()).Write());
            Assert.AreEqual("0,2,0", UnlockClaim.Parse("x,2").Write());
            Assert.AreEqual("5,0,0", UnlockClaim.Parse("99,-4,0,7").Write());
            Assert.AreEqual(0, UnlockClaim.Parse(null).LevelOf(SpeciesId.Moth));
        }

        [Test]
        public void Claim_FromANewAccount_IsZeroEverywhere_ThenTracksFinishedLives()
        {
            var parts = new PartsEvolutionService(new AccountProgressionData());
            Assert.AreEqual("0,0,0", UnlockClaim.From(parts).Write());

            parts.RecordFinishedLife(SpeciesId.Moth, PartsEvolutionRules.XpToReach(2), EvolutionXpSource.Marsh);
            Assert.AreEqual("0,2,0", UnlockClaim.From(parts).Write());
        }

        [Test]
        public void ArenaLives_DoNotCountAsPlayed()
        {
            var parts = new PartsEvolutionService(new AccountProgressionData());
            parts.RecordFinishedLife(SpeciesId.Moth, 500, EvolutionXpSource.Arena);
            Assert.AreEqual(0, UnlockClaim.From(parts).LevelOf(SpeciesId.Moth));
        }
    }
}
