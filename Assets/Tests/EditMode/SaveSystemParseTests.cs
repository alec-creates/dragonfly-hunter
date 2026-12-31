using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class SaveSystemParseTests
    {
        // A file from before versioning: no Version, no Recap, a lineage waiting on the old evolution screen.
        private const string OldSave =
            "{\"Lineage\":{\"Generation\":4,\"EvolutionPoints\":12,\"PartTiers\":[1,2,0,0],\"AwaitingEvolution\":true,"
            + "\"SpeciesChosen\":true,\"LineageId\":77},"
            + "\"GeneticMemory\":30,\"BestGeneration\":6,\"UnlockedGenes\":[\"old-gene\"]}";

        [Test]
        public void EmptyText_IsAFreshSave()
        {
            SaveLoadResult result = SaveSystem.Parse("");

            Assert.AreEqual(SaveLoadStatus.Fresh, result.Status);
            Assert.AreEqual(SaveSystem.CurrentVersion, result.Data.Version);
            Assert.AreEqual(1, result.Data.Lineage.Generation);
            Assert.IsFalse(result.Data.Recap.Pending);
            Assert.Greater(result.Data.Lineage.LineageId, 0);
            Assert.AreEqual(SaveLoadStatus.Fresh, SaveSystem.Parse(null).Status);
        }

        [TestCase("{")]
        [TestCase("not json")]
        [TestCase("{\"Lineage\":{\"PartTiers\":[1,2]}}")]
        public void UnreadableText_IsCorrupt_AndStartsFresh(string json)
        {
            SaveLoadResult result = SaveSystem.Parse(json);

            Assert.AreEqual(SaveLoadStatus.Corrupt, result.Status);
            Assert.IsNotNull(result.Data);
            Assert.AreEqual(1, result.Data.Lineage.Generation);
            Assert.IsFalse(result.Data.Lineage.AwaitingEvolution);
            Assert.AreEqual(0, result.Data.GeneticMemory);
            Assert.AreEqual(SaveSystem.CurrentVersion, result.Data.Version);
            Assert.IsNotEmpty(result.Detail);
        }

        [Test, Category("Smoke")]
        public void AnOldSave_KeepsWhatOutlivesALineageAndStartsANewOne()
        {
            SaveLoadResult result = SaveSystem.Parse(OldSave);

            Assert.AreEqual(SaveLoadStatus.Upgraded, result.Status);
            Assert.AreEqual(0, result.FoundVersion);
            SaveData data = result.Data;
            Assert.AreEqual(SaveSystem.CurrentVersion, data.Version);
            Assert.AreEqual(1, data.Lineage.Generation);
            Assert.IsFalse(data.Lineage.AwaitingEvolution);
            Assert.IsFalse(data.Lineage.SpeciesChosen);
            Assert.AreEqual(30, data.Lineage.EvolutionPoints);
            Assert.Greater(data.Lineage.LineageId, 0);
            Assert.AreNotEqual(77, data.Lineage.LineageId);
            Assert.IsFalse(data.Recap.Pending);
            Assert.AreEqual(30, data.GeneticMemory);
            Assert.AreEqual(6, data.BestGeneration);
            CollectionAssert.AreEqual(new[] { "old-gene" }, data.UnlockedGenes);
        }

        [Test]
        public void AnOldSave_StartingBonusIsCapped()
        {
            SaveLoadResult result = SaveSystem.Parse(OldSave.Replace("\"GeneticMemory\":30", "\"GeneticMemory\":900"));

            Assert.AreEqual(GameSession.MaxStartingBonus, result.Data.Lineage.EvolutionPoints);
            Assert.AreEqual(900, result.Data.GeneticMemory);
        }

        [Test]
        public void ACurrentSaveWithAPendingRecap_LoadsAsWrittenAndKeepsTheRecap()
        {
            var written = new SaveData { Version = SaveSystem.CurrentVersion, GeneticMemory = 12 };
            written.Lineage.Generation = 3;
            written.Lineage.LineageId = 41;
            written.Recap = new LifeRecap { Pending = true, LineageEnded = true, Generation = 3, SecondsAlive = 130, Hunts = 4, Cause = "Eaten by a fish" };

            SaveLoadResult result = SaveSystem.Parse(JsonUtility.ToJson(written));

            Assert.AreEqual(SaveLoadStatus.Loaded, result.Status);
            Assert.AreEqual(SaveSystem.CurrentVersion, result.FoundVersion);
            Assert.AreEqual(3, result.Data.Lineage.Generation);
            Assert.AreEqual(41, result.Data.Lineage.LineageId);
            Assert.AreEqual(12, result.Data.GeneticMemory);
            LifeRecap recap = result.Data.Recap;
            Assert.IsTrue(recap.Pending);
            Assert.IsTrue(recap.LineageEnded);
            Assert.AreEqual(3, recap.Generation);
            Assert.AreEqual(130, recap.SecondsAlive);
            Assert.AreEqual(4, recap.Hunts);
            Assert.AreEqual("Eaten by a fish", recap.Cause);
        }

        [Test]
        public void AVersionTwoSave_KeepsTheLineage_AndGetsEmptyPartRecords()
        {
            const string versionTwo =
                "{\"Version\":2,\"Lineage\":{\"Generation\":5,\"EvolutionPoints\":9,\"PartTiers\":[1,0,2,0],\"Species\":1,"
                + "\"SpeciesChosen\":true,\"LineageId\":88},\"GeneticMemory\":14,"
                + "\"Account\":{\"EcoPoints\":61,\"UnlockedSpecies\":[2],\"UnlockedNodeIds\":[\"mo_bloom_sense\"]}}";

            SaveLoadResult result = SaveSystem.Parse(versionTwo);

            Assert.AreEqual(SaveLoadStatus.Upgraded, result.Status);
            Assert.AreEqual(2, result.FoundVersion);
            SaveData data = result.Data;
            Assert.AreEqual(3, SaveSystem.CurrentVersion);
            Assert.AreEqual(SaveSystem.CurrentVersion, data.Version);
            Assert.AreEqual(5, data.Lineage.Generation);
            Assert.AreEqual(88, data.Lineage.LineageId);
            Assert.AreEqual(SpeciesId.Moth, data.Lineage.SpeciesId);
            Assert.IsNotNull(data.Lineage.PartLoadouts);
            Assert.IsEmpty(data.Lineage.PartLoadouts);
        }

        [Test, Category("Smoke")]
        public void ASaveFromThePartsEra_StillLoads_AndKeepsItsLineageThroughARoundTrip()
        {
            const string json =
                "{\"Version\":3,\"Lineage\":{\"Generation\":4,\"PartTiers\":[1,0,0,0],\"Species\":0,\"SpeciesChosen\":true,\"LineageId\":12,"
                + "\"PartLoadouts\":[{\"Species\":0,\"PartIds\":[\"df_razor_wings\",\"removed_part\"]}]},"
                + "\"Account\":{\"EcoPoints\":210,\"SpeciesEvolution\":[{\"Species\":0,\"Xp\":160}],"
                + "\"UnlockedPartIds\":[\"df_razor_wings\"],\"ReachedMilestoneIds\":[\"dragonfly_first_hunt\"]},"
                + "\"Recap\":{\"Progress\":\"Dragonfly Lv 3: Razor Wings unlocked\"}}";

            SaveLoadResult first = SaveSystem.Parse(json);
            Assert.AreEqual(SaveLoadStatus.Loaded, first.Status);
            SaveLoadResult again = SaveSystem.Parse(JsonUtility.ToJson(first.Data));

            Assert.AreEqual(SaveLoadStatus.Loaded, again.Status);
            SaveData data = again.Data;
            Assert.AreEqual(4, data.Lineage.Generation);
            CollectionAssert.AreEqual(new[] { "df_razor_wings", "removed_part" }, data.Lineage.PartLoadouts[0].PartIds);
        }

        [Test]
        public void BrokenPartRecords_AreCleanedOnLoad()
        {
            const string json =
                "{\"Version\":3,\"Lineage\":{\"PartTiers\":[0,0,0,0],\"PartLoadouts\":[{\"Species\":2}]}}";

            SaveLoadResult result = SaveSystem.Parse(json);

            Assert.AreEqual(SaveLoadStatus.Loaded, result.Status);
            Assert.IsNotNull(result.Data.Lineage.PartLoadouts[0].PartIds);
        }

        [Test, Category("Smoke")]
        public void ANewerSave_IsUnsupported_AndStartsFresh()
        {
            var written = new SaveData { Version = 99, GeneticMemory = 500 };

            SaveLoadResult result = SaveSystem.Parse(JsonUtility.ToJson(written));

            Assert.AreEqual(SaveLoadStatus.Unsupported, result.Status);
            Assert.AreEqual(99, result.FoundVersion);
            Assert.AreEqual(0, result.Data.GeneticMemory);
            Assert.AreEqual(1, result.Data.Lineage.Generation);
            Assert.AreEqual(SaveSystem.CurrentVersion, result.Data.Version);
        }
    }
}
