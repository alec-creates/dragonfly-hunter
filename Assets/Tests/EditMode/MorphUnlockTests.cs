using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class MorphUnlockTests
    {
        private static string Complete(BloodlineProgress bloodline, SpeciesId species)
        {
            Assert.IsTrue(bloodline.CompleteLife(species, GrowthStage.ApexElder, out MorphDefinition unlocked));
            return unlocked?.Id;
        }

        [Test]
        public void ApexElderLives_UnlockEachSpeciesMorphsInOrder()
        {
            var bloodline = new BloodlineProgress();

            Assert.AreEqual(MorphCatalog.CrimsonDarner, Complete(bloodline, SpeciesId.Dragonfly));
            Assert.AreEqual(MorphCatalog.OrchidMantis, Complete(bloodline, SpeciesId.PrayingMantis));
            Assert.AreEqual(MorphCatalog.EmperorBlue, Complete(bloodline, SpeciesId.Dragonfly));
            Assert.AreEqual(MorphCatalog.ObsidianShadowwing, Complete(bloodline, SpeciesId.Dragonfly));

            Assert.IsNull(Complete(bloodline, SpeciesId.Dragonfly), "nothing left to unlock");
            Assert.AreEqual(5, bloodline.BloodlineCount, "the bloodline still grows");
        }

        [Test]
        public void EarlierStages_UnlockNothing()
        {
            var bloodline = new BloodlineProgress();
            foreach (GrowthStage stage in new[] { GrowthStage.Nymph, GrowthStage.YoungAdult, GrowthStage.Prime })
                Assert.IsFalse(bloodline.CompleteLife(SpeciesId.Dragonfly, stage, out _), stage.ToString());

            Assert.AreEqual(0, bloodline.BloodlineCount);
            Assert.IsFalse(bloodline.IsUnlocked(MorphCatalog.CrimsonDarner));
        }

        [Test]
        public void ADeadApexElder_LeavesTheBloodlineAlone()
        {
            // A death only writes the recap and resets the life; neither may touch the bloodline.
            var bloodline = new BloodlineProgress();
            var life = new LifeProgress();
            life.BecomeAdult();
            life.Tick(GrowthLifecycle.ApexElderPoints / GrowthLifecycle.SurvivalPointsPerSecond);
            Assert.AreEqual(GrowthStage.ApexElder, life.Growth.Stage);

            life.WriteTo(new LifeRecap { LineageEnded = true }, SpeciesId.Dragonfly);
            Assert.IsFalse(life.BloodlineEarned);
            life.Reset();

            Assert.IsFalse(bloodline.CompleteLife(SpeciesId.Dragonfly, life.Growth.Stage, out _));
            Assert.AreEqual(0, bloodline.BloodlineCount);
        }

        [Test]
        public void ALifeCountsOnce_AndANewLifeMayCountAgain()
        {
            var life = new LifeProgress();
            life.MarkBloodlineEarned();
            Assert.IsTrue(life.BloodlineEarned);
            life.Reset();
            Assert.IsFalse(life.BloodlineEarned);
        }

        [Test]
        public void DefaultLook_IsAlwaysAvailable()
        {
            var bloodline = new BloodlineProgress();
            Assert.IsTrue(bloodline.IsUnlocked(MorphCatalog.DefaultId));
            Assert.IsTrue(bloodline.TryWear(SpeciesId.Dragonfly, MorphCatalog.DefaultId));
            Assert.IsNull(bloodline.WornMorph(SpeciesId.Dragonfly));
        }

        [Test]
        public void OnlyUnlockedMorphsOfTheSpecies_CanBeWorn()
        {
            var bloodline = new BloodlineProgress();
            Assert.IsFalse(bloodline.TryWear(SpeciesId.Dragonfly, MorphCatalog.CrimsonDarner), "locked");

            Complete(bloodline, SpeciesId.Dragonfly);
            Complete(bloodline, SpeciesId.Dragonfly);
            Assert.IsFalse(bloodline.TryWear(SpeciesId.PrayingMantis, MorphCatalog.CrimsonDarner), "another species'");
            Assert.IsFalse(bloodline.TryWear(SpeciesId.Dragonfly, "no_such_morph"));

            Assert.IsTrue(bloodline.TryWear(SpeciesId.Dragonfly, MorphCatalog.CrimsonDarner));
            Assert.IsTrue(bloodline.TryWear(SpeciesId.Dragonfly, MorphCatalog.EmperorBlue));
            Assert.AreEqual(MorphCatalog.EmperorBlue, bloodline.WornMorph(SpeciesId.Dragonfly).Id);
            Assert.AreEqual(1, bloodline.Data.WornMorphs.Count);
            Assert.IsNull(bloodline.WornMorph(SpeciesId.PrayingMantis));
        }

        [Test]
        public void Moth_HasNoMorphs()
        {
            Assert.IsEmpty(MorphCatalog.For(SpeciesId.Moth));
            Assert.IsNull(Complete(new BloodlineProgress(), SpeciesId.Moth));
        }

        [Test]
        public void PrestigeLooks_GrowThenStopAtTheCap()
        {
            Assert.AreEqual(0f, BloodlinePrestige.ExtraSheen(0));
            Assert.Greater(BloodlinePrestige.ExtraSheen(2), BloodlinePrestige.ExtraSheen(1));
            Assert.AreEqual(BloodlinePrestige.ExtraSheen(BloodlinePrestige.CountCap), BloodlinePrestige.ExtraSheen(500));
            Assert.LessOrEqual(BloodlinePrestige.ScarShare(500), 0.2f);
        }
    }
}
