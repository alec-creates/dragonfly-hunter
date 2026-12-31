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
            SaveSystem.Save(new SaveData { GeneticMemory = 30 }, path);
            string written = File.ReadAllText(path);

            SaveLoadResult locked;
            using (new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                locked = SaveSystem.LoadWithReport(path, SaveFileBackup.TryCopyAside);
            SaveSystem.Save(locked.Data, path);

            Assert.AreEqual(SaveLoadStatus.Unreadable, locked.Status);
            Assert.AreEqual(written, File.ReadAllText(path));
            Assert.AreEqual(1, Directory.GetFiles(directory).Length);
            // The next launch can read it again.
            Assert.AreEqual(30, SaveSystem.LoadWithReport(path, SaveFileBackup.TryCopyAside).Data.GeneticMemory);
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
    }
}
