using System.IO;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class SaveSystemFileTests
    {
        private string directory;
        private string path;

        [SetUp]
        public void SetUp()
        {
            directory = Path.Combine(Path.GetTempPath(), "dragonfly-save-" + Path.GetRandomFileName());
            Directory.CreateDirectory(directory);
            path = Path.Combine(directory, "lineage.json");
        }

        [TearDown]
        public void TearDown() => Directory.Delete(directory, true);

        [Test, Category("Smoke")]
        public void ALockedSave_IsNotCorrupt_AndIsNeverWrittenOver()
        {
            SaveSystem.Save(new SaveData { BestGeneration = 30 }, path);
            string written = File.ReadAllText(path);

            SaveLoadResult locked;
            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                locked = SaveSystem.LoadWithReport(path, SaveFileBackup.TryCopyAside);
            SaveSystem.Save(locked.Data, path);

            Assert.AreEqual(SaveLoadStatus.Unreadable, locked.Status);
            Assert.AreEqual(written, File.ReadAllText(path));
            Assert.AreEqual(1, Directory.GetFiles(directory).Length);
            // The next launch can read it again.
            Assert.AreEqual(30, SaveSystem.LoadWithReport(path, SaveFileBackup.TryCopyAside).Data.BestGeneration);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void ACorruptSave_IsReplacedOnlyOnceItIsCopiedAside(bool copied)
        {
            File.WriteAllText(path, "{ broken");

            SaveLoadResult result = SaveSystem.LoadWithReport(path, _ => copied);
            SaveSystem.Save(result.Data, path);

            Assert.AreEqual(SaveLoadStatus.Corrupt, result.Status);
            Assert.AreEqual(copied, File.ReadAllText(path) != "{ broken");
        }

        // Before version 2 the lineage is started over by design; what outlives a lineage is kept from every version.
        [TestCase(0, 1)]
        [TestCase(1, 1)]
        [TestCase(2, 5)]
        [TestCase(3, 5)]
        public void ASaveFullOfRetiredPoints_LoadsKeepsItsProgress_AndSavesAgainWithoutThem(int version, int generation)
        {
            File.WriteAllText(path,
                "{\"Version\":" + version + ",\"Lineage\":{\"Generation\":5,\"EvolutionPoints\":9,\"PartTiers\":[1,0,2,0],\"Species\":2,"
                + "\"SpeciesChosen\":true,\"LineageId\":88},\"GeneticMemory\":14,\"BestGeneration\":7,"
                + "\"Account\":{\"EcoPoints\":2147483647,\"UnlockedSpecies\":[1,2],\"UnlockedNodeIds\":[\"mo_bloom_sense\"],"
                + "\"SpeciesEvolution\":[{\"Species\":0,\"Xp\":160}],\"UnlockedPartIds\":[\"df_razor_wings\"],"
                + "\"ReachedMilestoneIds\":[\"dragonfly_first_hunt\"]},"
                + "\"Recap\":{\"Pending\":true,\"Generation\":5,\"EcoPoints\":68,\"Hunts\":4}}");

            SaveLoadResult first = SaveSystem.LoadWithReport(path, SaveFileBackup.TryCopyAside);
            Assert.AreEqual(version == SaveSystem.CurrentVersion ? SaveLoadStatus.Loaded : SaveLoadStatus.Upgraded, first.Status);
            Assert.IsTrue(SaveSystem.Save(first.Data, path));
            string saved = File.ReadAllText(path);
            StringAssert.DoesNotContain("EcoPoints", saved);
            StringAssert.DoesNotContain("EvolutionPoints", saved);
            StringAssert.DoesNotContain("GeneticMemory", saved);

            SaveLoadResult again = SaveSystem.LoadWithReport(path, SaveFileBackup.TryCopyAside);
            Assert.AreEqual(SaveLoadStatus.Loaded, again.Status);
            Assert.AreEqual(generation, again.Data.Lineage.Generation);
            Assert.AreEqual(7, again.Data.BestGeneration);
            if (version < SaveSystem.OldestKeptLineageVersion) return;
            Assert.AreEqual(88, again.Data.Lineage.LineageId);
            Assert.AreEqual(SpeciesId.PrayingMantis, again.Data.Lineage.SpeciesId);
            Assert.IsTrue(again.Data.Recap.Pending);
            Assert.AreEqual(4, again.Data.Recap.Hunts);
        }
    }
}
