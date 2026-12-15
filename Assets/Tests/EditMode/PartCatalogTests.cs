using System;
using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class PartCatalogTests
    {
        [Test]
        public void Slots_MatchTheDesign()
        {
            CollectionAssert.AreEqual(
                new[] { PartSlot.Wings, PartSlot.Mouth, PartSlot.Forelegs, PartSlot.Eyes, PartSlot.Abdomen, PartSlot.Coloration },
                (PartSlot[])Enum.GetValues(typeof(PartSlot)));
            Assert.AreEqual(6, PartCatalog.SlotCount);
        }

        [Test]
        public void EverySpecies_HasOneFreeDefaultInEverySlot()
        {
            foreach (SpeciesId species in Enum.GetValues(typeof(SpeciesId)))
            {
                foreach (PartSlot slot in Enum.GetValues(typeof(PartSlot)))
                {
                    CatalogPart part = PartCatalog.GetDefault(species, slot);
                    Assert.IsNotNull(part, species + " " + slot);
                    Assert.IsTrue(part.IsDefault);
                    Assert.AreEqual(species, part.SourceSpecies);
                    Assert.AreEqual(slot, part.Slot);
                    Assert.AreEqual(0, part.ComplexityOn(species));
                    Assert.AreEqual(1, part.UnlockLevel);
                }
            }
        }

        [Test]
        public void EveryPart_HasALookAnAbilityAndATradeOff()
        {
            var ids = new HashSet<string>();
            foreach (CatalogPart part in PartCatalog.All)
            {
                Assert.IsTrue(ids.Add(part.Id), "duplicate " + part.Id);
                Assert.IsNotEmpty(part.LookId, part.Id);
                Assert.IsNotEmpty(part.Look, part.Id);
                Assert.IsTrue(part.HasAbilityEffect, part.Id);
                Assert.IsNotEmpty(part.AbilitySummary, part.Id);
                Assert.IsTrue(part.HasTradeOff, part.Id);
                Assert.IsNotEmpty(part.TradeOffSummary, part.Id);
                Assert.That(part.UnlockLevel, Is.InRange(1, PartsEvolutionRules.MaxLevel), part.Id);
                if (!part.IsDefault) Assert.That(part.Complexity, Is.InRange(1, 3), part.Id);
            }
        }

        [Test]
        public void EveryPart_FitsEveryBody()
        {
            foreach (CatalogPart part in PartCatalog.All)
                foreach (SpeciesId species in Enum.GetValues(typeof(SpeciesId)))
                    Assert.IsTrue(part.FitsSpecies(species), part.Id + " on " + species);
        }

        [TestCase("df_speedy_wings", PartSlot.Wings, 2, 2)]
        [TestCase("df_hawk_eyes", PartSlot.Eyes, 2, 1)]
        [TestCase("df_razor_wings", PartSlot.Wings, 3, 3)]
        [TestCase("df_snapping_jaws", PartSlot.Mouth, 3, 2)]
        [TestCase("df_gripping_legs", PartSlot.Forelegs, 4, 2)]
        [TestCase("df_fuel_abdomen", PartSlot.Abdomen, 4, 1)]
        [TestCase("df_iridescent_veins", PartSlot.Coloration, 4, 1)]
        [TestCase("mo_night_vision_eyes", PartSlot.Eyes, 2, 2)]
        [TestCase("mo_silent_wings", PartSlot.Wings, 2, 2)]
        [TestCase("mo_scale_dust_legs", PartSlot.Forelegs, 3, 2)]
        [TestCase("mo_long_proboscis", PartSlot.Mouth, 3, 1)]
        [TestCase("mo_pollen_abdomen", PartSlot.Abdomen, 4, 1)]
        [TestCase("mo_bark_camo", PartSlot.Coloration, 4, 1)]
        [TestCase("mo_luna_eyespots", PartSlot.Coloration, 5, 2)]
        [TestCase("ma_swivel_head", PartSlot.Eyes, 2, 1)]
        [TestCase("ma_gliding_wings", PartSlot.Wings, 3, 1)]
        [TestCase("ma_raptorial_forelegs", PartSlot.Forelegs, 3, 3)]
        [TestCase("ma_crushing_mandibles", PartSlot.Mouth, 4, 2)]
        [TestCase("ma_reed_abdomen", PartSlot.Abdomen, 4, 2)]
        [TestCase("ma_lichen_shell", PartSlot.Coloration, 4, 1)]
        public void UnlockableParts_MatchTheDesignTables(string id, PartSlot slot, int level, int complexity)
        {
            CatalogPart part = PartCatalog.Get(id);

            Assert.IsNotNull(part, id);
            Assert.IsFalse(part.IsDefault);
            Assert.AreEqual(slot, part.Slot);
            Assert.AreEqual(level, part.UnlockLevel);
            Assert.AreEqual(complexity, part.Complexity);
        }

        [Test]
        public void TheCatalog_HasTheDesignsSignatureAbilities()
        {
            Assert.AreEqual(PartAbility.NightVision, PartCatalog.Get("mo_night_vision_eyes").Abilities);
            Assert.AreEqual(PartAbility.RarePreyIndicator, PartCatalog.Get("df_hawk_eyes").Abilities);
            Assert.AreEqual(PartAbility.DashDamage, PartCatalog.Get("df_razor_wings").Abilities);
            Assert.AreEqual(PartAbility.Grab, PartCatalog.Get("ma_raptorial_forelegs").Abilities);
            Assert.AreEqual(1f, PartCatalog.Get("ma_raptorial_forelegs").AbilitySeconds);
            Assert.AreEqual(1, PartCatalog.Get("mo_pollen_abdomen").ExtraEggs);
            Assert.AreEqual(PartDrawback.NoBite, PartCatalog.Get("mo_long_proboscis").Drawbacks);
        }

        [Test]
        public void SituationalEffects_ApplyOnlyInTheirSituation()
        {
            CatalogPart sheen = PartCatalog.Get("df_blue_sheen");
            Assert.AreEqual(0f, sheen.BonusFor(Stat.FishSight), 1e-6f);
            Assert.AreEqual(-0.10f, sheen.BonusFor(Stat.FishSight, PartCondition.OverWater), 1e-6f);
            Assert.AreEqual(0.10f, sheen.BonusFor(Stat.Visibility, PartCondition.Sunlight | PartCondition.OverWater), 1e-6f);

            CatalogPart leaf = PartCatalog.Get("ma_leaf_green");
            Assert.AreEqual(0f, leaf.BonusFor(Stat.Visibility, PartCondition.Still), 1e-6f);
            Assert.AreEqual(-0.15f, leaf.BonusFor(Stat.Visibility, PartCondition.Still | PartCondition.InReeds), 1e-6f);
        }

        [Test]
        public void HeavyMantisParts_CostMoreOnSmallerBodies()
        {
            CatalogPart forelegs = PartCatalog.Get("ma_raptorial_forelegs");
            CatalogPart lichen = PartCatalog.Get("ma_lichen_shell");

            Assert.AreEqual(3, forelegs.ComplexityOn(SpeciesId.PrayingMantis));
            Assert.AreEqual(3 + PartsEvolutionRules.HeavyPartExtraComplexity, forelegs.ComplexityOn(SpeciesId.Dragonfly));
            Assert.AreEqual(3 + PartsEvolutionRules.HeavyPartExtraComplexity, forelegs.ComplexityOn(SpeciesId.Moth));
            Assert.AreEqual(1, lichen.ComplexityOn(SpeciesId.Moth));
        }

        [Test]
        public void Get_FindsByIdAndRejectsUnknown()
        {
            Assert.AreEqual("Speedy Wings", PartCatalog.Get("df_speedy_wings").Name);
            Assert.IsNull(PartCatalog.Get("no_such_part"));
            Assert.IsNull(PartCatalog.Get(null));
            Assert.IsNull(PartCatalog.GetDefault((SpeciesId)99, PartSlot.Eyes));
        }

        [Test]
        public void CopyFitting_ListsThePartsForASlot()
        {
            var parts = new List<CatalogPart>();
            PartCatalog.CopyFitting(SpeciesId.Dragonfly, PartSlot.Coloration, parts);

            CollectionAssert.Contains(parts, PartCatalog.Get("df_blue_sheen"));
            CollectionAssert.Contains(parts, PartCatalog.Get("mo_luna_eyespots"));
            foreach (CatalogPart part in parts) Assert.AreEqual(PartSlot.Coloration, part.Slot);
        }

        [Test]
        public void LevelCurve_IsTheDesignCurve()
        {
            Assert.AreEqual(0, PartsEvolutionRules.XpToReach(1));
            Assert.AreEqual(60, PartsEvolutionRules.XpToReach(2));
            Assert.AreEqual(160, PartsEvolutionRules.XpToReach(3));
            Assert.AreEqual(320, PartsEvolutionRules.XpToReach(4));
            Assert.AreEqual(540, PartsEvolutionRules.XpToReach(5));
            Assert.AreEqual(1, PartsEvolutionRules.LevelForXp(-5));
            Assert.AreEqual(1, PartsEvolutionRules.LevelForXp(59));
            Assert.AreEqual(2, PartsEvolutionRules.LevelForXp(60));
            Assert.AreEqual(4, PartsEvolutionRules.LevelForXp(539));
            Assert.AreEqual(5, PartsEvolutionRules.LevelForXp(int.MaxValue));
        }
    }
}
