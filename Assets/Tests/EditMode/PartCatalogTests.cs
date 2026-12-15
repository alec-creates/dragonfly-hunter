using System;
using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class PartCatalogTests
    {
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
                    Assert.AreEqual(0, part.Complexity);
                    Assert.AreEqual(1, part.UnlockLevel);
                    Assert.IsTrue(part.FitsSpecies(species));
                }
            }
        }

        [Test]
        public void EveryPart_HasALookAnEffectAndATradeOff()
        {
            var ids = new HashSet<string>();
            foreach (CatalogPart part in PartCatalog.All)
            {
                Assert.IsTrue(ids.Add(part.Id), "duplicate " + part.Id);
                Assert.IsNotEmpty(part.LookId, part.Id);
                Assert.IsTrue(part.Modifiers.Length > 0 || part.Abilities != PartAbility.None, part.Id);
                Assert.IsNotEmpty(part.TradeOffs, part.Id);
                Assert.IsNotEmpty(part.TradeOffSummary, part.Id);
                Assert.IsTrue(part.FitsSpecies(part.SourceSpecies), part.Id);
                Assert.That(part.UnlockLevel, Is.InRange(1, PartsEvolutionRules.MaxLevel), part.Id);
                Assert.That(part.Complexity, Is.InRange(0, PartsEvolutionRules.ComplexityBudget), part.Id);
            }
        }

        [Test]
        public void TheCatalog_CoversTheDesignAbilities()
        {
            PartAbility all = PartAbility.None;
            foreach (CatalogPart part in PartCatalog.All) all |= part.Abilities;

            Assert.IsTrue((all & PartAbility.NightVision) != 0);
            Assert.IsTrue((all & PartAbility.RarePreyIndicator) != 0);
            Assert.IsTrue((all & PartAbility.DashDamage) != 0);
        }

        [Test]
        public void Get_FindsByIdAndRejectsUnknown()
        {
            Assert.AreEqual("Hawker Wings", PartCatalog.Get("df_hawker_wings").Name);
            Assert.IsNull(PartCatalog.Get("no_such_part"));
            Assert.IsNull(PartCatalog.Get(null));
            Assert.IsNull(PartCatalog.GetDefault((SpeciesId)99, PartSlot.Eyes));
        }

        [Test]
        public void CopyFitting_ListsOnlyPartsThatMountOnTheSpecies()
        {
            var parts = new List<CatalogPart>();
            PartCatalog.CopyFitting(SpeciesId.Dragonfly, PartSlot.Mouthparts, parts);

            CollectionAssert.Contains(parts, PartCatalog.Get("df_hinged_labium"));
            CollectionAssert.Contains(parts, PartCatalog.Get("ma_lunge_mandibles"));
            CollectionAssert.DoesNotContain(parts, PartCatalog.Get("mo_proboscis"));
            foreach (CatalogPart part in parts) Assert.AreEqual(PartSlot.Mouthparts, part.Slot);
        }

        [Test]
        public void TradeOffs_CountTowardTheBonus()
        {
            CatalogPart wings = PartCatalog.Get("df_hawker_wings");

            Assert.AreEqual(0.12f, wings.BonusFor(Stat.FlySpeed), 1e-5f);
            Assert.AreEqual(0.10f, wings.BonusFor(Stat.HungerDrain), 1e-5f);
            Assert.AreEqual(0f, wings.BonusFor(Stat.FishSight), 1e-5f);
        }

        [Test]
        public void LevelCurve_StartsAtOneAndCapsAtMax()
        {
            Assert.AreEqual(1, PartsEvolutionRules.LevelForXp(0));
            Assert.AreEqual(1, PartsEvolutionRules.LevelForXp(-5));
            Assert.AreEqual(1, PartsEvolutionRules.LevelForXp(PartsEvolutionRules.XpToReach(2) - 1));
            Assert.AreEqual(2, PartsEvolutionRules.LevelForXp(PartsEvolutionRules.XpToReach(2)));
            Assert.AreEqual(PartsEvolutionRules.MaxLevel, PartsEvolutionRules.LevelForXp(int.MaxValue));
            for (int level = 2; level <= PartsEvolutionRules.MaxLevel; level++)
                Assert.Greater(PartsEvolutionRules.XpToReach(level), PartsEvolutionRules.XpToReach(level - 1));
        }
    }
}
