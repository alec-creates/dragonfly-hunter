using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class JuvenileCatalogTests
    {
        [TestCase(SpeciesId.Dragonfly, LifeStageId.Nymph)]
        [TestCase(SpeciesId.Moth, LifeStageId.Larva)]
        [TestCase(SpeciesId.PrayingMantis, LifeStageId.Nymph)]
        public void EveryPlayableSpeciesHasAJuvenileAtItsFirstStage(SpeciesId species, LifeStageId stage)
        {
            JuvenileDefinition juvenile = JuvenileCatalog.Get(species);
            Assert.IsNotNull(juvenile, species.ToString());
            Assert.AreEqual(stage, juvenile.Stage);
            Assert.IsTrue(SpeciesCatalog.TryGetFirstStage(species, out LifeStageId first));
            Assert.AreEqual(first, juvenile.Stage);
            Assert.IsTrue(JuvenileCatalog.Has(species));
        }

        [Test]
        public void TheMantisNymphMoltsIntoTheAdult()
        {
            Assert.IsTrue(SpeciesCatalog.TryGetNextStage(SpeciesId.PrayingMantis, LifeStageId.Nymph, out LifeStageId next));
            Assert.AreEqual(LifeStageId.Adult, next);
            Assert.IsTrue(SpeciesCatalog.TryGetLastStage(SpeciesId.PrayingMantis, out LifeStageId last));
            Assert.AreEqual(LifeStageId.Adult, last);
        }

        [Test]
        public void TheMantisNymphIsNamedAndLivesInTheReeds()
        {
            JuvenileDefinition nymph = JuvenileCatalog.Get(SpeciesId.PrayingMantis);
            Assert.AreEqual("Mantis nymph", nymph.Name);
            Assert.AreEqual("the reeds", nymph.Habitat);
            Assert.IsTrue(nymph.MoltsInCover);
        }

        [TestCase(SpeciesId.Dragonfly)]
        [TestCase(SpeciesId.Moth)]
        [TestCase(SpeciesId.PrayingMantis)]
        public void EveryJuvenileIsSeenByOthersOnline(SpeciesId species)
        {
            // The opening feeding frenzy is shared: rivals see each other's nymph, larva or nymph in the nursery.
            Assert.IsTrue(JuvenileCatalog.Get(species).SharedOnline, species.ToString());
            Assert.IsTrue(JuvenileCatalog.IsSharedOnline(species), species.ToString());
        }

        [Test]
        public void NoCatalogJuvenileIsLocalOnly()
        {
            foreach (JuvenileDefinition juvenile in JuvenileCatalog.All) Assert.IsTrue(juvenile.SharedOnline, juvenile.Name);
        }

        [Test]
        public void EachSpeciesIsListedOnceWithAName()
        {
            for (int i = 0; i < JuvenileCatalog.All.Length; i++)
            {
                Assert.IsFalse(string.IsNullOrEmpty(JuvenileCatalog.All[i].Name));
                for (int j = 0; j < i; j++) Assert.AreNotEqual(JuvenileCatalog.All[j].Species, JuvenileCatalog.All[i].Species);
            }
        }

        [Test]
        public void TheMantisNymphHasItsOwnCombatProfile()
        {
            Assert.IsTrue(SpeciesCombatTuning.CreateDefault(SpeciesId.PrayingMantis).TryGetStage(LifeStageId.Nymph, out StageCombatTuning nymph));
            Assert.Greater(nymph.MaxVitality, 0f);
        }
    }
}
