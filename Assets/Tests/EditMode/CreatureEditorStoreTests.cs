using System.IO;
using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class CreatureEditorStoreTests
    {
        private string root;

        [SetUp]
        public void SetUp()
        {
            root = Path.Combine(Path.GetTempPath(), "dh-creature-store-" + System.Guid.NewGuid().ToString("N"));
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(root)) Directory.Delete(root, true);
        }

        [Test]
        public void SavesAndLoadsNamedBuilds()
        {
            var store = new CreatureBuildStore(root);
            CreatureBlueprint bp = CreatureTemplate.Create(SpeciesId.PrayingMantis);
            bp.Name = "Reed Ghost";
            bp.AddAttachment(new PartAttachment("ma_triangle_eyes", 0.95f, 50f, true));
            bp.Attachments[0].Paint(new Color32(10, 200, 30, 255));
            bp.BodyAccentColor = new Color32(9, 8, 7, 255);

            string key = store.Save(bp);
            Assert.AreEqual("Reed Ghost", key);
            Assert.IsTrue(File.Exists(Path.Combine(root, "Reed Ghost.json")));
            Assert.IsTrue(store.Exists("Reed Ghost"));

            Assert.IsTrue(store.TryLoad("Reed Ghost", out CreatureBlueprint loaded));
            Assert.AreEqual("Reed Ghost", loaded.Name);
            Assert.AreEqual(SpeciesId.PrayingMantis, loaded.Species);
            Assert.AreEqual(1, loaded.AttachmentCount);
            Assert.AreEqual(new Color32(10, 200, 30, 255), loaded.Attachments[0].Color);
            Assert.AreEqual(new Color32(9, 8, 7, 255), loaded.BodyAccentColor);
        }

        [Test]
        public void SavingTheSameNameOverwrites()
        {
            var store = new CreatureBuildStore(root);
            CreatureBlueprint bp = CreatureTemplate.Create(SpeciesId.Moth);
            bp.Name = "Dusty";
            store.Save(bp);
            bp.AddAttachment(new PartAttachment("mo_soft_eyes", 0.9f, 60f, true));
            store.Save(bp);
            Assert.AreEqual(1, store.ListNames().Count);
            Assert.IsTrue(store.TryLoad("Dusty", out CreatureBlueprint loaded));
            Assert.AreEqual(1, loaded.AttachmentCount);
            Assert.IsFalse(File.Exists(Path.Combine(root, "Dusty.json.tmp")));
        }

        [Test]
        public void ListsBuildsAlphabeticallyAndDeletes()
        {
            var store = new CreatureBuildStore(root);
            Assert.AreEqual(0, store.ListNames().Count, "missing folder lists nothing");
            foreach (string name in new[] { "zeta", "Alpha", "mid" })
            {
                CreatureBlueprint bp = CreatureTemplate.Create(SpeciesId.Dragonfly);
                bp.Name = name;
                store.Save(bp);
            }
            CollectionAssert.AreEqual(new[] { "Alpha", "mid", "zeta" }, store.ListNames());
            Assert.IsTrue(store.Delete("mid"));
            Assert.IsFalse(store.Delete("mid"));
            CollectionAssert.AreEqual(new[] { "Alpha", "zeta" }, store.ListNames());
        }

        [Test]
        public void UnsafeNamesBecomeSafeFileKeys()
        {
            Assert.AreEqual("a_b_c", CreatureBuildStore.KeyFor("a/b\\c"));
            Assert.AreEqual("Creature", CreatureBuildStore.KeyFor("   "));
            Assert.AreEqual("Creature", CreatureBuildStore.KeyFor(null));
            Assert.AreEqual("__", CreatureBuildStore.KeyFor(".."));
            Assert.AreEqual("my bug-1_x", CreatureBuildStore.KeyFor(" my bug-1_x "));
            Assert.AreEqual(CreatureBlueprint.MaxNameLength, CreatureBuildStore.KeyFor(new string('x', 100)).Length);
            Assert.AreEqual("caf_", CreatureBuildStore.KeyFor("café"));
        }

        [Test]
        public void MissingOrBrokenFilesFailToLoad()
        {
            var store = new CreatureBuildStore(root);
            Assert.IsFalse(store.TryLoad("nope", out CreatureBlueprint none));
            Assert.IsNull(none);
            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, "broken.json"), "{ not json");
            Assert.IsFalse(store.TryLoad("broken", out none));
            Assert.IsNull(none);
        }

        [Test]
        public void GameStoreLivesUnderPersistentData()
        {
            CreatureBuildStore store = CreatureBuildStore.AtPersistentData();
            Assert.AreEqual(Path.Combine(Application.persistentDataPath, "Creatures"), store.Root);
        }
    }
}
