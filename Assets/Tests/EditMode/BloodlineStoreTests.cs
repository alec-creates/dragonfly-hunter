using System.IO;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class BloodlineStoreTests
    {
        private sealed class MemoryStore : ISettingsStore
        {
            public string Json;
            public bool Locked;

            public SettingsRead Read(out string json)
            {
                json = Locked ? null : Json;
                return Locked ? SettingsRead.Failed : Json == null ? SettingsRead.Missing : SettingsRead.Found;
            }

            public bool TrySave(string json)
            {
                Json = json;
                return true;
            }
        }

        private static void AssertFresh(BloodlineProgress bloodline)
        {
            Assert.AreEqual(0, bloodline.BloodlineCount);
            Assert.IsFalse(bloodline.InstinctsUnlocked);
            Assert.AreEqual(InstinctId.None, bloodline.ActiveInstinct);
            Assert.IsNull(bloodline.WornMorph(SpeciesId.Dragonfly));
        }

        [Test, Category("Smoke")]
        public void RoundTrip_KeepsCountMorphsAndInstinct()
        {
            var disk = new MemoryStore();
            var store = new BloodlineStore(disk);
            BloodlineProgress bloodline = store.Load();
            bloodline.CompleteLife(SpeciesId.Dragonfly, GrowthStage.ApexElder, out _);
            bloodline.CompleteLife(SpeciesId.PrayingMantis, GrowthStage.ApexElder, out _);
            Assert.IsTrue(bloodline.TryWear(SpeciesId.Dragonfly, MorphCatalog.CrimsonDarner));
            Assert.IsTrue(bloodline.TryWear(SpeciesId.PrayingMantis, MorphCatalog.OrchidMantis));
            Assert.IsTrue(bloodline.TryPickInstinct(InstinctId.SunWarmUp));
            Assert.IsTrue(store.Save(bloodline));

            BloodlineProgress loaded = new BloodlineStore(disk).Load();

            Assert.AreEqual(2, loaded.BloodlineCount);
            Assert.AreEqual(MorphCatalog.OrchidMantis, loaded.LastUnlocked.Id);
            Assert.AreEqual(MorphCatalog.CrimsonDarner, loaded.WornMorph(SpeciesId.Dragonfly).Id);
            Assert.AreEqual(MorphCatalog.OrchidMantis, loaded.WornMorph(SpeciesId.PrayingMantis).Id);
            Assert.AreEqual(InstinctId.SunWarmUp, loaded.ActiveInstinct);
            Assert.AreEqual(MorphCatalog.EmperorBlue, loaded.NextMorph(SpeciesId.Dragonfly).Id);
        }

        [Test]
        public void LastUnlocked_IsEmptyWhenTheLatestLifeHadNothingLeftToUnlock()
        {
            var bloodline = new BloodlineProgress();
            Assert.IsNull(bloodline.LastUnlocked);
            bloodline.CompleteLife(SpeciesId.PrayingMantis, GrowthStage.ApexElder, out _);
            Assert.AreEqual(MorphCatalog.OrchidMantis, bloodline.LastUnlocked.Id);
            bloodline.CompleteLife(SpeciesId.PrayingMantis, GrowthStage.ApexElder, out _);
            Assert.IsNull(bloodline.LastUnlocked);

            Assert.IsNull(new BloodlineProgress(new BloodlineData { LastUnlocked = MorphCatalog.CrimsonDarner }).LastUnlocked, "never unlocked");
            Assert.IsNull(new BloodlineProgress(new BloodlineData { LastUnlocked = null }).LastUnlocked);
        }

        [Test]
        public void MissingFile_LoadsAFreshBloodline() => AssertFresh(new BloodlineStore(new MemoryStore()).Load());

        [TestCase("")]
        [TestCase("not json {")]
        [TestCase("{ \"BloodlineCount\": -4, \"UnlockedMorphs\": [\"nope\"], \"WornMorphs\": [\"crimson_darner\"], \"Instinct\": \"SilentPerch\" }")]
        [TestCase("{ \"Instinct\": \"99\" }")]
        public void CorruptFile_LoadsAFreshBloodline_AndCanBeSavedAgain(string json)
        {
            var disk = new MemoryStore { Json = json };
            var store = new BloodlineStore(disk);
            BloodlineProgress bloodline = store.Load();
            AssertFresh(bloodline);

            bloodline.CompleteLife(SpeciesId.Dragonfly, GrowthStage.ApexElder, out _);
            Assert.IsTrue(store.Save(bloodline));
            Assert.AreEqual(1, new BloodlineStore(disk).Load().BloodlineCount);
        }

        [Test, Category("Smoke")]
        public void UnreadableFile_IsNeverWrittenOver()
        {
            var disk = new MemoryStore { Json = "{ \"BloodlineCount\": 7 }", Locked = true };
            var store = new BloodlineStore(disk);
            BloodlineProgress bloodline = store.Load();
            AssertFresh(bloodline);
            Assert.IsFalse(store.Save(bloodline));

            disk.Locked = false;
            Assert.AreEqual(7, store.Load().BloodlineCount);
        }

        [Test]
        public void CorruptFile_IsCopiedAside_BeforeItIsReplaced()
        {
            string directory = Path.Combine(Path.GetTempPath(), "dragonfly-bloodline-" + Path.GetRandomFileName());
            try
            {
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, BloodlineStore.FileName);
                const string broken = "{ \"BloodlineCount\": 7,";
                File.WriteAllText(path, broken);

                BloodlineStore.AtPath(path).Load();
                // Replaced by the load itself, so the next launch has nothing to copy again.
                Assert.AreNotEqual(broken, File.ReadAllText(path));

                string[] copies = Directory.GetFiles(directory, "bloodline.corrupt-*.json");
                Assert.AreEqual(1, copies.Length);
                Assert.AreEqual(broken, File.ReadAllText(copies[0]));

                // With no file at the backup path the copy fails, and then the document must stay.
                var disk = new MemoryStore { Json = broken };
                var uncopied = new BloodlineStore(disk, Path.Combine(directory, "missing.json"));
                Assert.IsFalse(uncopied.Save(uncopied.Load()));
                Assert.AreEqual(broken, disk.Json);
            }
            finally
            {
                if (Directory.Exists(directory)) Directory.Delete(directory, true);
            }
        }

        [Test]
        public void NewerFile_PlaysWithWhatIsKnown_AndIsNeverWrittenOver()
        {
            string newer = "{ \"Version\": 2, \"BloodlineCount\": 7, \"UnlockedMorphs\": [\"" + MorphCatalog.CrimsonDarner + "\", \"from_the_future\"] }";
            var disk = new MemoryStore { Json = newer };
            var store = new BloodlineStore(disk);
            BloodlineProgress bloodline = store.Load();

            Assert.AreEqual(7, bloodline.BloodlineCount);
            Assert.IsTrue(bloodline.IsUnlocked(MorphCatalog.CrimsonDarner));
            Assert.IsFalse(store.Save(bloodline));
            Assert.AreEqual(newer, disk.Json);
        }

        [Test]
        public void Instincts_WaitForTheFirstMorph_AndOneIsActiveAtATime()
        {
            var bloodline = new BloodlineProgress();
            Assert.IsFalse(bloodline.TryPickInstinct(InstinctId.SilentPerch));
            Assert.AreEqual(InstinctId.None, bloodline.ActiveInstinct);

            bloodline.CompleteLife(SpeciesId.PrayingMantis, GrowthStage.ApexElder, out _);
            Assert.IsTrue(bloodline.TryPickInstinct(InstinctId.SilentPerch));
            Assert.IsTrue(bloodline.TryPickInstinct(InstinctId.WiderFocus));
            Assert.AreEqual(InstinctId.WiderFocus, bloodline.ActiveInstinct);
        }

        [Test]
        public void EachInstinct_ChangesOnlyItsOwnThing()
        {
            foreach (InstinctId instinct in InstinctCatalog.All)
            {
                Assert.AreEqual(instinct == InstinctId.SilentPerch, InstinctCatalog.PerchDetectScale(instinct) < 1f);
                Assert.AreEqual(instinct == InstinctId.SunWarmUp, InstinctCatalog.PerchRegenScale(instinct) > 1f);
                Assert.AreEqual(instinct == InstinctId.WiderFocus, InstinctCatalog.FocusConeScale(instinct) > 1f);
            }
        }

        [Test]
        public void SunWarmUp_SpeedsPerchRecoveryOnly()
        {
            float Recovered(bool perched, float scale)
            {
                var stamina = new FlightStamina();
                stamina.TrySpendIntercept();
                stamina.TrySpendIntercept();
                stamina.Tick(FlightStamina.DefaultRegenDelay + 0.5f, perched, scale);
                return stamina.Level;
            }

            Assert.Greater(Recovered(true, InstinctCatalog.SunWarmUpRegen), Recovered(true, 1f));
            Assert.AreEqual(Recovered(false, 1f), Recovered(false, InstinctCatalog.SunWarmUpRegen));
        }
    }
}
