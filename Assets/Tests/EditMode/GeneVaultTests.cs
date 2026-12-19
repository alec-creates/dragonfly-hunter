using System.Collections.Generic;
using System.IO;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class GeneVaultTests
    {
        private string root;

        [SetUp]
        public void SetUp() => root = Path.Combine(Path.GetTempPath(), "dh-gene-vault-" + System.Guid.NewGuid().ToString("N"));

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        private static GeneSample Sample(string id, int ep = 8)
        {
            Assert.IsTrue(GeneSample.TryCreate(id, "", ep, out GeneSample sample));
            return sample;
        }

        [Test]
        public void BankingUnlocksNewGenesAndPaysEp()
        {
            var save = new SaveData();
            GeneBankResult result = GeneVault.Bank(save, new List<GeneSample> { Sample(EvolutionCatalog.JetFinId, 8), Sample(EvolutionCatalog.TurboWingsId, 5) });
            Assert.AreEqual(2, result.Banked);
            Assert.AreEqual(13, result.BonusEp);
            CollectionAssert.AreEquivalent(new[] { EvolutionCatalog.JetFinId, EvolutionCatalog.TurboWingsId }, save.UnlockedGenes);
            Assert.AreEqual(2, result.NewGeneNames.Count);
            Assert.IsTrue(result.Discoveries[0].IsFirstDiscovery);
        }

        [Test]
        public void ARepeatGeneIsSavedOnceButStillPays()
        {
            var save = new SaveData();
            save.UnlockedGenes.Add(EvolutionCatalog.JetFinId);
            GeneBankResult result = GeneVault.Bank(save, new List<GeneSample> { Sample(EvolutionCatalog.JetFinId), Sample(EvolutionCatalog.JetFinId) });
            Assert.AreEqual(1, save.UnlockedGenes.Count);
            Assert.AreEqual(2, result.Duplicates);
            Assert.AreEqual(16, result.BonusEp);
            Assert.IsEmpty(result.NewGeneNames);
            Assert.IsFalse(result.Discoveries[0].IsFirstDiscovery);
        }

        [Test]
        public void BankingNothingChangesNothing()
        {
            var save = new SaveData();
            GeneBankResult result = GeneVault.Bank(save, new List<GeneSample>());
            Assert.AreEqual(0, result.Banked);
            Assert.IsEmpty(save.UnlockedGenes);
            Assert.AreEqual(0, GeneVault.Bank(null, null).Banked);
        }

        [Test]
        public void BankedGenesSurviveASaveRoundTrip()
        {
            var save = new SaveData { Version = SaveSystem.CurrentVersion };
            GeneVault.Bank(save, new List<GeneSample> { Sample(EvolutionCatalog.LuminousSightId) });
            SaveLoadResult loaded = SaveSystem.Parse(JsonUtility.ToJson(save));
            Assert.AreEqual(SaveLoadStatus.Loaded, loaded.Status);
            CollectionAssert.Contains(loaded.Data.UnlockedGenes, EvolutionCatalog.LuminousSightId);
        }

        [Test]
        public void BankingNeverTouchesBlueprintsOrTheLineage()
        {
            var store = new CreatureBuildStore(root);
            CreatureBlueprint blueprint = CreatureTemplate.Create(SpeciesId.Dragonfly);
            blueprint.Name = "Sky Lance";
            store.Save(blueprint);
            string path = store.PathFor("Sky Lance");
            byte[] before = File.ReadAllBytes(path);
            System.DateTime stamp = File.GetLastWriteTimeUtc(path);

            var save = new SaveData();
            save.Lineage.EvolutionPoints = 12;
            save.Lineage.PartLoadouts.Add(new SpeciesLoadoutRecord { Species = (int)SpeciesId.Dragonfly, PartIds = new List<string> { "df_part" } });
            string lineageBefore = JsonUtility.ToJson(save.Lineage);
            string accountBefore = JsonUtility.ToJson(save.Account);

            GeneVault.Bank(save, new List<GeneSample> { Sample(EvolutionCatalog.ChitinPlatingId), Sample(EvolutionCatalog.JetFinId) });

            Assert.AreEqual(lineageBefore, JsonUtility.ToJson(save.Lineage), "lineage and part loadouts untouched");
            Assert.AreEqual(accountBefore, JsonUtility.ToJson(save.Account));
            CollectionAssert.AreEqual(before, File.ReadAllBytes(path), "saved blueprint untouched");
            Assert.AreEqual(stamp, File.GetLastWriteTimeUtc(path));
            Assert.AreEqual(1, store.ListNames().Count);
        }
    }
}
