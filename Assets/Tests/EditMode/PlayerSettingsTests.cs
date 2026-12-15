using System;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class PlayerSettingsTests
    {
        [Test]
        public void Defaults_MatchThePlaytestBaseline()
        {
            PlayerSettings settings = PlayerSettings.CreateDefault();

            Assert.AreEqual(PlayerSettings.SchemaVersion, settings.LoadedSchemaVersion);
            Assert.AreEqual(1f, settings.MasterVolume);
            Assert.AreEqual(0.8f, settings.MusicVolume);
            Assert.AreEqual(1f, settings.SfxVolume);
            Assert.AreEqual(0.8f, settings.AmbienceVolume);
            Assert.AreEqual(1f, settings.CreatureVolume);
            Assert.AreEqual(1f, settings.VoiceVolume);
            Assert.AreEqual(VoiceMode.PushToTalk, settings.VoiceMode);
            Assert.AreEqual("V", settings.PushToTalkBinding);
            Assert.AreEqual(1f, settings.MicInputGain);
            Assert.AreEqual(1f, settings.MouseSensitivity);
            Assert.AreEqual(1f, settings.GamepadSensitivity);
            Assert.IsFalse(settings.InvertY);
            Assert.AreEqual(70f, settings.FieldOfView);
            Assert.AreEqual(1f, settings.ScreenShake);
            Assert.IsFalse(settings.CaptionsEnabled);
            Assert.IsTrue(settings.VoiceChatEnabled);
            Assert.AreEqual(0.8f, settings.EffectiveMusicVolume, 0.0001f);
            Assert.AreEqual(1f, settings.EffectiveSfxVolume, 0.0001f);
            Assert.AreEqual(1f, settings.EffectiveVoiceVolume, 0.0001f);
        }

        [TestCase(-1f, 0f)]
        [TestCase(0f, 0f)]
        [TestCase(0.25f, 0.25f)]
        [TestCase(1f, 1f)]
        [TestCase(4f, 1f)]
        public void Volumes_ClampToTheUnitInterval(float input, float expected)
        {
            PlayerSettings settings = PlayerSettings.CreateDefault();
            settings.MasterVolume = input;
            settings.MusicVolume = input;
            settings.SfxVolume = input;
            settings.VoiceVolume = input;

            Assert.AreEqual(expected, settings.MasterVolume);
            Assert.AreEqual(expected, settings.MusicVolume);
            Assert.AreEqual(expected, settings.SfxVolume);
            Assert.AreEqual(expected, settings.VoiceVolume);
        }

        [Test]
        public void NonFiniteNumbers_KeepThePreviousValue()
        {
            PlayerSettings settings = PlayerSettings.CreateDefault();
            settings.MasterVolume = 0.4f;
            settings.FieldOfView = 80f;
            settings.MicInputGain = 1.5f;

            settings.MasterVolume = float.NaN;
            settings.FieldOfView = float.PositiveInfinity;
            settings.MicInputGain = float.NegativeInfinity;
            settings.MouseSensitivity = float.NaN;

            Assert.AreEqual(0.4f, settings.MasterVolume);
            Assert.AreEqual(80f, settings.FieldOfView);
            Assert.AreEqual(1.5f, settings.MicInputGain);
            Assert.AreEqual(1f, settings.MouseSensitivity);
        }

        [Test]
        public void LookAndComfort_ClampToTheirRanges()
        {
            PlayerSettings settings = PlayerSettings.CreateDefault();
            settings.MouseSensitivity = 0.01f;
            settings.GamepadSensitivity = 9f;
            settings.FieldOfView = 10f;
            settings.ScreenShake = 3f;
            settings.MicInputGain = -2f;

            Assert.AreEqual(PlayerSettings.MinLookSensitivity, settings.MouseSensitivity);
            Assert.AreEqual(PlayerSettings.MaxLookSensitivity, settings.GamepadSensitivity);
            Assert.AreEqual(PlayerSettings.MinFieldOfView, settings.FieldOfView);
            Assert.AreEqual(PlayerSettings.MaxScreenShake, settings.ScreenShake);
            Assert.AreEqual(PlayerSettings.MinMicInputGain, settings.MicInputGain);

            settings.FieldOfView = 200f;
            settings.MicInputGain = 8f;
            Assert.AreEqual(PlayerSettings.MaxFieldOfView, settings.FieldOfView);
            Assert.AreEqual(PlayerSettings.MaxMicInputGain, settings.MicInputGain);
        }

        [Test]
        public void PushToTalkBinding_TrimsAndRejectsBlankOrControlText()
        {
            PlayerSettings settings = PlayerSettings.CreateDefault();
            int calls = 0;
            settings.Changed += () => calls++;

            Assert.IsTrue(PlayerSettings.TryNormalizePushToTalkBinding("  Left Shift  ", out string normalized));
            Assert.AreEqual("Left Shift", normalized);

            settings.PushToTalkBinding = "  <Keyboard>/v  ";
            Assert.AreEqual("<Keyboard>/v", settings.PushToTalkBinding);
            Assert.AreEqual(1, calls);

            settings.PushToTalkBinding = "   ";
            settings.PushToTalkBinding = null;
            settings.PushToTalkBinding = "V\n";
            settings.PushToTalkBinding = new string('k', PlayerSettings.MaxPushToTalkBindingLength + 1);

            Assert.AreEqual("<Keyboard>/v", settings.PushToTalkBinding);
            Assert.AreEqual(1, calls);
            Assert.IsFalse(PlayerSettings.TryNormalizePushToTalkBinding("bad\tkey", out _));
        }

        [Test]
        public void UnknownVoiceMode_IsIgnored()
        {
            PlayerSettings settings = PlayerSettings.CreateDefault();
            settings.VoiceMode = VoiceMode.OpenMic;
            settings.VoiceMode = (VoiceMode)9;
            Assert.AreEqual(VoiceMode.OpenMic, settings.VoiceMode);
        }

        [Test]
        public void Changed_FiresWhenTheStoredValueDiffers_AndNotWhenItClampsBack()
        {
            PlayerSettings settings = PlayerSettings.CreateDefault();
            int calls = 0;
            settings.Changed += () => calls++;

            settings.MasterVolume = 1f;
            settings.MasterVolume = 5f;
            Assert.AreEqual(0, calls);

            settings.InvertY = true;
            settings.InvertY = true;
            Assert.AreEqual(1, calls);
            Assert.IsTrue(settings.InvertY);
        }

        [Test]
        public void Edit_RaisesOneNotificationForSeveralChanges()
        {
            PlayerSettings settings = PlayerSettings.CreateDefault();
            int calls = 0;
            string seen = null;
            settings.Changed += () =>
            {
                calls++;
                seen = settings.VoiceMode + " " + settings.FieldOfView;
            };

            settings.Edit(draft =>
            {
                draft.VoiceMode = VoiceMode.OpenMic;
                draft.FieldOfView = 90f;
                draft.CaptionsEnabled = true;
                Assert.AreEqual(0, calls);
            });

            Assert.AreEqual(1, calls);
            Assert.AreEqual("OpenMic 90", seen);
        }

        [Test]
        public void Edit_WithNoDifference_DoesNotNotify()
        {
            PlayerSettings settings = PlayerSettings.CreateDefault();
            int calls = 0;
            settings.Changed += () => calls++;
            settings.Edit(draft => draft.MasterVolume = 1f);
            Assert.AreEqual(0, calls);
        }

        [Test]
        public void Edit_NotifiesForChangesMadeBeforeAThrow()
        {
            PlayerSettings settings = PlayerSettings.CreateDefault();
            int calls = 0;
            settings.Changed += () => calls++;

            Assert.Throws<InvalidOperationException>(() => settings.Edit(draft =>
            {
                draft.CaptionsEnabled = true;
                throw new InvalidOperationException("stop");
            }));

            Assert.IsTrue(settings.CaptionsEnabled);
            Assert.AreEqual(1, calls);
        }

        [Test]
        public void Handler_CanAdjustAnotherSetting()
        {
            PlayerSettings settings = PlayerSettings.CreateDefault();
            int calls = 0;
            settings.Changed += () =>
            {
                calls++;
                if (!settings.InvertY) settings.InvertY = true;
            };

            settings.MouseSensitivity = 1.5f;

            Assert.AreEqual(1.5f, settings.MouseSensitivity);
            Assert.IsTrue(settings.InvertY);
            Assert.AreEqual(2, calls);
        }

        [Test]
        public void EffectiveVoice_IsZeroWhileChatIsMuted_WithoutForgettingTheSlider()
        {
            PlayerSettings settings = PlayerSettings.CreateDefault();
            settings.MasterVolume = 0.5f;
            settings.VoiceVolume = 0.5f;
            settings.VoiceChatEnabled = false;

            Assert.AreEqual(0f, settings.EffectiveVoiceVolume);
            Assert.AreEqual(0.5f, settings.VoiceVolume);
            settings.VoiceChatEnabled = true;
            Assert.AreEqual(0.25f, settings.EffectiveVoiceVolume, 0.0001f);
        }

        [Test]
        public void ResetToDefaults_RestoresTheBaselineOnce()
        {
            PlayerSettings settings = PlayerSettings.CreateDefault();
            settings.Edit(draft =>
            {
                draft.VoiceMode = VoiceMode.OpenMic;
                draft.InvertY = true;
                draft.FieldOfView = 100f;
                draft.ScreenShake = 0f;
            });
            int calls = 0;
            settings.Changed += () => calls++;

            settings.ResetToDefaults();

            Assert.AreEqual(1, calls);
            Assert.AreEqual(PlayerSettings.CreateDefault(), settings);
            settings.ResetToDefaults();
            Assert.AreEqual(1, calls);
        }

        [Test]
        public void Clone_CopiesValuesAndNotSubscribers()
        {
            PlayerSettings settings = PlayerSettings.CreateDefault();
            settings.GamepadSensitivity = 2f;
            int originalCalls = 0;
            settings.Changed += () => originalCalls++;

            PlayerSettings clone = settings.Clone();
            clone.GamepadSensitivity = 3f;

            Assert.AreEqual(2f, settings.GamepadSensitivity);
            Assert.AreEqual(3f, clone.GamepadSensitivity);
            Assert.AreEqual(0, originalCalls);
            Assert.AreEqual(settings.GetHashCode(), settings.Clone().GetHashCode());
        }

        [Test]
        public void CopyFrom_ReplacesValuesAndNotifiesOnce()
        {
            PlayerSettings source = PlayerSettings.CreateDefault();
            source.Edit(draft =>
            {
                draft.SfxVolume = 0.2f;
                draft.PushToTalkBinding = "LeftAlt";
            });
            PlayerSettings target = PlayerSettings.CreateDefault();
            int calls = 0;
            target.Changed += () => calls++;

            target.CopyFrom(source);
            target.CopyFrom(target);

            Assert.AreEqual(1, calls);
            Assert.AreEqual(source, target);
            Assert.AreEqual("LeftAlt", target.PushToTalkBinding);
        }

        [Test]
        public void Edit_RejectsANullDelegate()
        {
            PlayerSettings settings = PlayerSettings.CreateDefault();
            Assert.Throws<ArgumentNullException>(() => settings.Edit(null));
            Assert.Throws<ArgumentNullException>(() => settings.CopyFrom(null));
        }
    }
}
