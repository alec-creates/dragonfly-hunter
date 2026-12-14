using System.IO;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class PlayerSettingsRepositoryTests
    {
        [Test]
        public void Load_RequiresAStore()
        {
            Assert.Throws<System.ArgumentNullException>(() => PlayerSettingsRepository.Load(null));
        }

        [Test]
        public void MissingDocument_StartsFromDefaults_AndSavesTheFirstChange()
        {
            var store = new InMemorySettingsStore();
            PlayerSettingsRepository repository = PlayerSettingsRepository.Load(store);
            int calls = 0;
            repository.Changed += () => calls++;

            Assert.AreEqual(PlayerSettingsRepository.LoadStatus.Missing, repository.Status);
            Assert.IsTrue(repository.LastSaveSucceeded);
            Assert.AreEqual(0, store.SaveCount);

            repository.Current.CaptionsEnabled = true;

            Assert.AreEqual(1, calls);
            Assert.AreEqual(1, store.SaveCount);
            Assert.IsTrue(repository.LastSaveSucceeded);
            PlayerSettingsRepository again = PlayerSettingsRepository.Load(store);
            Assert.AreEqual(PlayerSettingsRepository.LoadStatus.Restored, again.Status);
            Assert.IsTrue(again.Current.CaptionsEnabled);
        }

        [Test]
        public void CorruptDocument_UsesDefaults_AndIsReplacedOnTheNextEdit()
        {
            var store = new InMemorySettingsStore("{");
            PlayerSettingsRepository repository = PlayerSettingsRepository.Load(store);

            Assert.AreEqual(PlayerSettingsRepository.LoadStatus.Unreadable, repository.Status);
            Assert.AreEqual(PlayerSettings.CreateDefault(), repository.Current);
            Assert.AreEqual(0, store.SaveCount);

            repository.Current.ScreenShake = 0f;

            Assert.AreEqual(SettingsRead.Found, store.Read(out string json));
            Assert.IsTrue(PlayerSettings.TryFromJson(json, out PlayerSettings loaded));
            Assert.AreEqual(0f, loaded.ScreenShake);
        }

        [Test]
        public void ReadableDocument_DoesNotWriteUntilSomethingChanges()
        {
            PlayerSettings original = PlayerSettings.CreateDefault();
            original.FieldOfView = 85f;
            var store = new InMemorySettingsStore(original.ToJson());
            PlayerSettingsRepository repository = PlayerSettingsRepository.Load(store);

            Assert.AreEqual(PlayerSettingsRepository.LoadStatus.Restored, repository.Status);
            Assert.AreEqual(85f, repository.Current.FieldOfView);
            Assert.AreEqual(0, store.SaveCount);

            repository.Current.Edit(draft =>
            {
                draft.InvertY = true;
                draft.MouseSensitivity = 1.2f;
            });

            Assert.AreEqual(1, store.SaveCount);
            Assert.IsTrue(PlayerSettings.TryFromJson(store.Read(out string json) == SettingsRead.Found ? json : null, out PlayerSettings loaded));
            Assert.IsTrue(loaded.InvertY);
            Assert.AreEqual(1.2f, loaded.MouseSensitivity, 0.0001f);
            Assert.AreEqual(85f, loaded.FieldOfView);
        }

        [Test]
        public void FailedRead_DoesNotOverwriteUntilASaveSucceeds()
        {
            var store = new ScriptedStore { NextRead = SettingsRead.Failed, NextSaveSucceeds = false };
            PlayerSettingsRepository repository = PlayerSettingsRepository.Load(store);

            Assert.AreEqual(PlayerSettingsRepository.LoadStatus.Unreadable, repository.Status);
            repository.Current.MusicVolume = 0.2f;

            Assert.AreEqual(0, store.Saves);
            Assert.IsFalse(repository.LastSaveSucceeded);
            Assert.AreEqual(0.2f, repository.Current.MusicVolume, 0.0001f);

            Assert.IsFalse(repository.TrySave());
            store.NextSaveSucceeds = true;
            Assert.IsTrue(repository.TrySave());
            Assert.IsTrue(repository.LastSaveSucceeded);

            repository.Current.MusicVolume = 0.4f;
            Assert.AreEqual(3, store.Saves);
            Assert.IsTrue(PlayerSettings.TryFromJson(store.Saved, out PlayerSettings loaded));
            Assert.AreEqual(0.4f, loaded.MusicVolume, 0.0001f);
        }

        [Test]
        public void FileStore_SurvivesARepositoryRoundTrip()
        {
            string directory = Path.Combine(Path.GetTempPath(), "dragonfly-settings-" + Path.GetRandomFileName());
            try
            {
                var store = new FileSettingsStore(Path.Combine(directory, PlayerSettings.FileName));
                PlayerSettingsRepository repository = PlayerSettingsRepository.Load(store);
                repository.Current.Edit(draft =>
                {
                    draft.VoiceMode = VoiceMode.OpenMic;
                    draft.PushToTalkBinding = "C";
                });

                PlayerSettingsRepository loaded = PlayerSettingsRepository.Load(store);
                Assert.AreEqual(VoiceMode.OpenMic, loaded.Current.VoiceMode);
                Assert.AreEqual("C", loaded.Current.PushToTalkBinding);
            }
            finally
            {
                if (Directory.Exists(directory)) Directory.Delete(directory, true);
            }
        }

        private sealed class ScriptedStore : ISettingsStore
        {
            public SettingsRead NextRead;
            public bool NextSaveSucceeds;
            public string Saved;
            public int Saves;

            public SettingsRead Read(out string json)
            {
                json = null;
                return NextRead;
            }

            public bool TrySave(string json)
            {
                Saves++;
                if (!NextSaveSucceeds) return false;
                Saved = json;
                return true;
            }
        }
    }
}
