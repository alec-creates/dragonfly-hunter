using System;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class SpeciesSelectTests
    {
        [Test, Category("Smoke")]
        public void OnlyTheDragonflyAndTheMantisAreOffered()
        {
            SpeciesId[] offered = Array.ConvertAll(SpeciesCatalog.Selectable, species => species.Id);

            Assert.AreEqual(new[] { SpeciesId.Dragonfly, SpeciesId.PrayingMantis }, offered);
        }

        [Test]
        public void EveryOfferedSpeciesIsFreeFromTheStartAndHasAJuvenile()
        {
            var account = new AccountProgressionService(new AccountProgressionData());
            foreach (SpeciesDefinition species in SpeciesCatalog.Selectable)
            {
                Assert.IsTrue(species.StartsUnlocked, species.Name);
                Assert.AreEqual(0, species.UnlockCost, species.Name);
                Assert.IsTrue(account.IsSpeciesUnlocked(species.Id), species.Name);
                Assert.IsTrue(JuvenileCatalog.Has(species.Id), species.Name);
            }
        }

        [Test]
        public void TheMothStaysInTheMarshWithoutBeingOffered()
        {
            Assert.IsNotNull(SpeciesCatalog.Get(SpeciesId.Moth));
            Assert.IsFalse(SpeciesCatalog.IsSelectable(SpeciesId.Moth));
            Assert.AreEqual(-1, SpeciesCatalog.SelectableIndexOf(SpeciesId.Moth));
        }

        [Test]
        public void CardIndexFollowsTheOfferedListNotTheSpeciesId()
        {
            Assert.AreEqual(0, SpeciesCatalog.SelectableIndexOf(SpeciesId.Dragonfly));
            Assert.AreEqual(1, SpeciesCatalog.SelectableIndexOf(SpeciesId.PrayingMantis));
        }

        [Test]
        public void ANewLineageNeedsAPickUntilItHasOne()
        {
            var lineage = new LineageData();
            Assert.IsTrue(lineage.NeedsSpeciesPick);

            lineage.ChooseSpecies(SpeciesId.PrayingMantis);

            Assert.IsFalse(lineage.NeedsSpeciesPick);
        }

        [TestCase(1)]
        [TestCase(4)]
        public void AnOldMothLineageGoesBackToSpeciesSelect(int generation)
        {
            string json = "{\"Version\":3,\"Lineage\":{\"Generation\":" + generation
                + ",\"PartTiers\":[0,0,0,0],\"Species\":1,\"SpeciesChosen\":true}}";

            LineageData lineage = SaveSystem.Parse(json).Data.Lineage;
            Assert.IsTrue(lineage.NeedsSpeciesPick);

            lineage.ChooseSpecies(SpeciesId.Dragonfly);
            Assert.IsFalse(lineage.NeedsSpeciesPick);
        }

        [Test]
        public void ALaterGenerationOfAPlayableSpeciesCarriesOn()
        {
            var lineage = new LineageData { Generation = 3, Species = (int)SpeciesId.PrayingMantis };

            Assert.IsFalse(lineage.NeedsSpeciesPick);
        }
    }
}
