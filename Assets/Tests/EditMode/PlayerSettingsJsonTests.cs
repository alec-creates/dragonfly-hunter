using System.Text;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class PlayerSettingsJsonTests
    {
        [Test]
        public void RoundTrip_PreservesEveryField()
        {
            PlayerSettings settings = PlayerSettings.CreateDefault();
            settings.Edit(draft =>
            {
                draft.MasterVolume = 0.5f;
                draft.MusicVolume = 0f;
                draft.SfxVolume = 0.25f;
                draft.VoiceVolume = 0.75f;
                draft.VoiceMode = VoiceMode.OpenMic;
                draft.PushToTalkBinding = "Left Shift";
                draft.MicInputGain = 1.25f;
                draft.MouseSensitivity = 0.4f;
                draft.GamepadSensitivity = 2.5f;
                draft.InvertY = true;
                draft.FieldOfView = 90f;
                draft.ScreenShake = 0.5f;
                draft.CaptionsEnabled = true;
                draft.VoiceChatEnabled = false;
            });

            Assert.IsTrue(PlayerSettings.TryFromJson(settings.ToJson(), out PlayerSettings loaded));

            Assert.AreEqual(settings, loaded);
            Assert.AreEqual(settings.ToJson(), loaded.ToJson());
            Assert.AreEqual(0f, loaded.EffectiveVoiceVolume);
        }

        [Test]
        public void DefaultDocument_IsStable()
        {
            string json = PlayerSettings.CreateDefault().ToJson();
            Assert.AreEqual(json, PlayerSettings.CreateDefault().ToJson());
            StringAssert.Contains("\"schemaVersion\": 1", json);
            StringAssert.Contains("\"voiceMode\": \"PushToTalk\"", json);
            StringAssert.Contains("\"pushToTalkBinding\": \"V\"", json);
            StringAssert.Contains("\"invertY\": false", json);
            StringAssert.Contains("\"voiceChatEnabled\": true", json);
            StringAssert.Contains("\"fieldOfView\": 70", json);
        }

        [Test]
        public void MissingFields_UseDefaults()
        {
            const string json = "{ \"schemaVersion\": 1, \"masterVolume\": 0.25 }";
            Assert.IsTrue(PlayerSettings.TryFromJson(json, out PlayerSettings settings));
            Assert.AreEqual(0.25f, settings.MasterVolume, 0.0001f);
            Assert.AreEqual(0.8f, settings.MusicVolume, 0.0001f);
            Assert.AreEqual(VoiceMode.PushToTalk, settings.VoiceMode);
            Assert.AreEqual("V", settings.PushToTalkBinding);
            Assert.AreEqual(70f, settings.FieldOfView);
            Assert.IsTrue(settings.VoiceChatEnabled);
        }

        [Test]
        public void EmptyObject_IsAValidDefaultDocument()
        {
            Assert.IsTrue(PlayerSettings.TryFromJson("{}", out PlayerSettings settings));
            Assert.AreEqual(PlayerSettings.CreateDefault(), settings);
            Assert.AreEqual(PlayerSettings.SchemaVersion, settings.LoadedSchemaVersion);
        }

        [Test]
        public void UnknownFields_AreKeptForTheNextSave()
        {
            const string json = "{ \"schemaVersion\": 4, \"masterVolume\": 0.5, \"futureFlag\": true, \"note\": \"hi\", \"nest\": {\"a\": 1, \"b\": [true, false]} }";
            Assert.IsTrue(PlayerSettings.TryFromJson(json, out PlayerSettings settings));

            Assert.AreEqual(4, settings.LoadedSchemaVersion);
            Assert.AreEqual(0.5f, settings.MasterVolume, 0.0001f);
            Assert.AreEqual(0.8f, settings.MusicVolume, 0.0001f);
            Assert.IsTrue(PlayerSettings.TryFromJson("{ \"schemaVersion\": 4, \"futureFlag\": true }", out PlayerSettings samePlay));
            Assert.AreEqual(PlayerSettings.CreateDefault(), samePlay);
            Assert.AreEqual(4, samePlay.LoadedSchemaVersion);

            string saved = settings.ToJson();
            StringAssert.Contains("\"schemaVersion\": 4", saved);
            StringAssert.Contains("\"futureFlag\": true", saved);
            StringAssert.Contains("\"note\": \"hi\"", saved);
            StringAssert.Contains("\"nest\": {\"a\": 1, \"b\": [true, false]}", saved);

            Assert.IsTrue(PlayerSettings.TryFromJson(saved, out PlayerSettings again));
            StringAssert.Contains("\"futureFlag\": true", again.ToJson());
        }

        [Test]
        public void DuplicateKeys_LastValueWins()
        {
            const string json = "{ \"masterVolume\": 0.2, \"masterVolume\": 0.6, \"extra\": 1, \"extra\": {\"ok\": true} }";
            Assert.IsTrue(PlayerSettings.TryFromJson(json, out PlayerSettings settings));
            Assert.AreEqual(0.6f, settings.MasterVolume, 0.0001f);
            StringAssert.Contains("\"extra\": {\"ok\": true}", settings.ToJson());
        }

        [Test]
        public void WrongTypes_FallBackFieldByField()
        {
            const string json = "{ \"masterVolume\": \"loud\", \"musicVolume\": true, \"voiceMode\": \"nope\", \"invertY\": 1, \"fieldOfView\": [], \"pushToTalkBinding\": 12, \"voiceChatEnabled\": \"yes\" }";
            Assert.IsTrue(PlayerSettings.TryFromJson(json, out PlayerSettings settings));
            Assert.AreEqual(1f, settings.MasterVolume);
            Assert.AreEqual(0.8f, settings.MusicVolume, 0.0001f);
            Assert.AreEqual(VoiceMode.PushToTalk, settings.VoiceMode);
            Assert.IsFalse(settings.InvertY);
            Assert.AreEqual(70f, settings.FieldOfView);
            Assert.AreEqual("V", settings.PushToTalkBinding);
            Assert.IsTrue(settings.VoiceChatEnabled);
        }

        [Test]
        public void OutOfRangeNumbers_ClampOnLoad()
        {
            const string json = "{ \"masterVolume\": 5, \"musicVolume\": -1, \"micInputGain\": 9, \"mouseSensitivity\": 0, \"gamepadSensitivity\": 8, \"fieldOfView\": 1, \"screenShake\": -4, \"masterVolume\": -0 }";
            Assert.IsTrue(PlayerSettings.TryFromJson(json, out PlayerSettings settings));
            Assert.AreEqual(0f, settings.MasterVolume);
            Assert.AreEqual(0f, settings.MusicVolume);
            Assert.AreEqual(2f, settings.MicInputGain);
            Assert.AreEqual(PlayerSettings.MinLookSensitivity, settings.MouseSensitivity);
            Assert.AreEqual(PlayerSettings.MaxLookSensitivity, settings.GamepadSensitivity);
            Assert.AreEqual(PlayerSettings.MinFieldOfView, settings.FieldOfView);
            Assert.AreEqual(0f, settings.ScreenShake);
            Assert.AreEqual(0f.GetHashCode(), settings.MasterVolume.GetHashCode());
        }

        [Test]
        public void NegativeZero_LoadsAsZero()
        {
            Assert.IsTrue(PlayerSettings.TryFromJson("{ \"screenShake\": -0 }", out PlayerSettings settings));
            Assert.AreEqual(0f, settings.ScreenShake);
            Assert.AreEqual(0f.GetHashCode(), settings.ScreenShake.GetHashCode());
        }

        [TestCase("PushToTalk", VoiceMode.PushToTalk)]
        [TestCase("open mic", VoiceMode.OpenMic)]
        [TestCase("open-mic", VoiceMode.OpenMic)]
        [TestCase("PUSH_TO_TALK", VoiceMode.PushToTalk)]
        public void VoiceMode_AcceptsLooseNames(string name, VoiceMode expected)
        {
            string json = "{ \"voiceMode\": \"" + name + "\" }";
            Assert.IsTrue(PlayerSettings.TryFromJson(json, out PlayerSettings settings));
            Assert.AreEqual(expected, settings.VoiceMode);
        }

        [TestCase("0", VoiceMode.PushToTalk)]
        [TestCase("1", VoiceMode.OpenMic)]
        [TestCase("1.0", VoiceMode.OpenMic)]
        [TestCase("2", VoiceMode.PushToTalk)]
        [TestCase("1.5", VoiceMode.PushToTalk)]
        public void VoiceMode_AcceptsWholeNumbers(string number, VoiceMode expected)
        {
            Assert.IsTrue(PlayerSettings.TryFromJson("{ \"voiceMode\": " + number + " }", out PlayerSettings settings));
            Assert.AreEqual(expected, settings.VoiceMode);
        }

        [Test]
        public void Strings_HonorEscapesAndALeadingBom()
        {
            const string json = "\uFEFF{ \"pushToTalkBinding\": \"\\u0056\", \"note\": \"line\\nbreak\" }";
            Assert.IsTrue(PlayerSettings.TryFromJson(json, out PlayerSettings settings));
            Assert.AreEqual("V", settings.PushToTalkBinding);
            StringAssert.Contains("\"note\": \"line\\nbreak\"", settings.ToJson());
        }

        [Test]
        public void BindingWithAControlCharacter_FallsBackToV()
        {
            Assert.IsTrue(PlayerSettings.TryFromJson("{ \"pushToTalkBinding\": \"V\\n\" }", out PlayerSettings settings));
            Assert.AreEqual("V", settings.PushToTalkBinding);
        }

        [Test]
        public void ExponentAndFractionalSchema_AreReadSafely()
        {
            Assert.IsTrue(PlayerSettings.TryFromJson("{ \"musicVolume\": 8e-1 }", out PlayerSettings exponent));
            Assert.AreEqual(0.8f, exponent.MusicVolume, 0.0001f);

            Assert.IsTrue(PlayerSettings.TryFromJson("{ \"schemaVersion\": 1.5, \"sfxVolume\": 0.3 }", out PlayerSettings fractional));
            Assert.AreEqual(PlayerSettings.SchemaVersion, fractional.LoadedSchemaVersion);
            Assert.AreEqual(0.3f, fractional.SfxVolume, 0.0001f);
        }

        [Test]
        public void Reset_DropsFutureFieldsAndTheFutureSchema()
        {
            Assert.IsTrue(PlayerSettings.TryFromJson("{ \"schemaVersion\": 9, \"cloud\": true, \"invertY\": true }", out PlayerSettings settings));
            settings.ResetToDefaults();
            Assert.AreEqual(PlayerSettings.SchemaVersion, settings.LoadedSchemaVersion);
            Assert.IsFalse(settings.ToJson().Contains("cloud"));
            Assert.IsFalse(settings.InvertY);
        }

        [Test]
        public void CopyAndClone_KeepFutureFields()
        {
            Assert.IsTrue(PlayerSettings.TryFromJson("{ \"schemaVersion\": 3, \"cloud\": false }", out PlayerSettings source));
            PlayerSettings clone = source.Clone();
            Assert.AreEqual(source.ToJson(), clone.ToJson());

            PlayerSettings target = PlayerSettings.CreateDefault();
            target.CopyFrom(source);
            Assert.AreEqual(3, target.LoadedSchemaVersion);
            StringAssert.Contains("\"cloud\": false", target.ToJson());
        }

        [Test]
        public void CorruptDocuments_DoNotThrow_AndReportFailure()
        {
            string nested = "{ \"bomb\": ";
            for (int i = 0; i < 40; i++) nested += "{";
            nested += "1";
            for (int i = 0; i < 40; i++) nested += "}";
            nested += " }";

            var junk = new[]
            {
                null,
                "",
                "   ",
                "{",
                "}",
                "[]",
                "null",
                "true",
                "\"hi\"",
                "{]",
                "{,}",
                "{\"a\":}",
                "{\"a\":1,}",
                "01",
                "{ \"masterVolume\": 01 }",
                "{ \"masterVolume\": NaN }",
                "{ \"a\": Infinity }",
                "{ \"a\": 'no' }",
                "{ \"masterVolume\": 1 } trailing",
                "{\"a\":\"" + new string('x', 5000) + "\"}",
                new string('{', 80),
                nested,
                "{ \"ok\": " + new string('[', 40) + "1" + new string(']', 40) + " }",
            };

            for (int i = 0; i < junk.Length; i++)
            {
                bool parsed = false;
                try
                {
                    parsed = PlayerSettings.TryFromJson(junk[i], out PlayerSettings settings);
                    Assert.IsNotNull(settings);
                }
                catch (System.Exception exception)
                {
                    Assert.Fail("Threw on " + i + ": " + exception.Message);
                }
                Assert.IsFalse(parsed, "Accepted junk case " + i);
            }
        }

        [Test]
        public void OversizedDocument_IsRejected()
        {
            var builder = new StringBuilder();
            builder.Append("{\"note\":\"");
            builder.Append('a', PlayerSettings.MaxJsonChars);
            builder.Append("\"}");
            Assert.IsFalse(PlayerSettings.TryFromJson(builder.ToString(), out PlayerSettings settings));
            Assert.AreEqual(PlayerSettings.CreateDefault(), settings);
        }

        [Test]
        public void QuotedBinding_RoundTripsBackslashes()
        {
            PlayerSettings settings = PlayerSettings.CreateDefault();
            settings.PushToTalkBinding = "A\\B\"C";
            Assert.IsTrue(PlayerSettings.TryFromJson(settings.ToJson(), out PlayerSettings loaded));
            Assert.AreEqual("A\\B\"C", loaded.PushToTalkBinding);
        }

        [Test]
        public void AmbienceAndCreatureVolumes_RoundTripAndDefaultWhenMissing()
        {
            PlayerSettings settings = PlayerSettings.CreateDefault();
            settings.Edit(draft =>
            {
                draft.AmbienceVolume = 0.25f;
                draft.CreatureVolume = 0.5f;
            });
            Assert.IsTrue(PlayerSettings.TryFromJson(settings.ToJson(), out PlayerSettings loaded));
            Assert.AreEqual(0.25f, loaded.AmbienceVolume, 0.0001f);
            Assert.AreEqual(0.5f, loaded.CreatureVolume, 0.0001f);

            // A settings file from before these sliders existed keeps the defaults.
            Assert.IsTrue(PlayerSettings.TryFromJson("{ \"schemaVersion\": 1, \"sfxVolume\": 0.3 }", out PlayerSettings old));
            Assert.AreEqual(PlayerSettings.DefaultAmbienceVolume, old.AmbienceVolume, 0.0001f);
            Assert.AreEqual(PlayerSettings.DefaultCreatureVolume, old.CreatureVolume, 0.0001f);
        }
    }
}
