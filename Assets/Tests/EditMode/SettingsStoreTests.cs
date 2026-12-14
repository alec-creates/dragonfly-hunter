using System.IO;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class SettingsStoreTests
    {
        [Test]
        public void MemoryStore_StartsEmpty_AndRemembersOneDocument()
        {
            var store = new InMemorySettingsStore();
            Assert.AreEqual(SettingsRead.Missing, store.Read(out string missing));
            Assert.IsNull(missing);
            Assert.IsFalse(store.TrySave(null));
            Assert.IsFalse(store.TrySave(""));
            Assert.AreEqual(0, store.SaveCount);

            Assert.IsTrue(store.TrySave("{\"ok\":true}"));
            Assert.AreEqual(1, store.SaveCount);
            Assert.AreEqual(SettingsRead.Found, store.Read(out string json));
            Assert.AreEqual("{\"ok\":true}", json);
        }

        [Test]
        public void MemoryStore_CanBeSeededWithoutCountingASave()
        {
            var store = new InMemorySettingsStore("{");
            Assert.AreEqual(SettingsRead.Found, store.Read(out string json));
            Assert.AreEqual("{", json);
            Assert.AreEqual(0, store.SaveCount);
        }

        [Test]
        public void FileStore_RoundTripsAndReplacesAtomically()
        {
            string directory = Path.Combine(Path.GetTempPath(), "dragonfly-settings-" + Path.GetRandomFileName());
            try
            {
                string path = Path.Combine(directory, "nested", PlayerSettings.FileName);
                var store = new FileSettingsStore(path);

                Assert.AreEqual(SettingsRead.Missing, store.Read(out string missing));
                Assert.IsNull(missing);

                Assert.IsTrue(store.TrySave("one"));
                Assert.AreEqual(SettingsRead.Found, store.Read(out string first));
                Assert.AreEqual("one", first);

                Assert.IsTrue(store.TrySave("two"));
                Assert.AreEqual(SettingsRead.Found, store.Read(out string second));
                Assert.AreEqual("two", second);
                Assert.IsFalse(File.Exists(path + ".tmp"));
            }
            finally
            {
                if (Directory.Exists(directory)) Directory.Delete(directory, true);
            }
        }

        [Test]
        public void FileStore_EmptyFileIsFound_AndABlockedPathFailsClosed()
        {
            string directory = Path.Combine(Path.GetTempPath(), "dragonfly-settings-" + Path.GetRandomFileName());
            try
            {
                Directory.CreateDirectory(directory);
                string emptyPath = Path.Combine(directory, "empty.json");
                File.WriteAllBytes(emptyPath, new byte[0]);
                var empty = new FileSettingsStore(emptyPath);
                Assert.AreEqual(SettingsRead.Found, empty.Read(out string text));
                Assert.AreEqual("", text);

                string blocker = Path.Combine(directory, "not-a-directory");
                File.WriteAllBytes(blocker, new byte[] { 1 });
                var blocked = new FileSettingsStore(Path.Combine(blocker, PlayerSettings.FileName));
                Assert.IsFalse(blocked.TrySave("{ }"));
                Assert.IsFalse(File.Exists(Path.Combine(blocker, PlayerSettings.FileName + ".tmp")));

                var directoryStore = new FileSettingsStore(directory);
                Assert.AreEqual(SettingsRead.Failed, directoryStore.Read(out string failed));
                Assert.IsNull(failed);
                Assert.IsFalse(directoryStore.TrySave("{ }"));

                var illegal = new FileSettingsStore("bad\0name.json");
                Assert.DoesNotThrow(() => illegal.Read(out string _));
                Assert.DoesNotThrow(() => illegal.TrySave("{ }"));
            }
            finally
            {
                if (Directory.Exists(directory)) Directory.Delete(directory, true);
            }
        }

        [Test]
        public void FileStore_RejectsABlankPath()
        {
            Assert.Throws<System.ArgumentException>(() => new FileSettingsStore("  "));
        }
    }
}
