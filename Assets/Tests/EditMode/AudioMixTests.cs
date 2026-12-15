using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class AudioMixTests
    {
        [Test]
        public void ToDecibels_MapsTheSliderOntoTheFader()
        {
            Assert.AreEqual(0f, AudioMix.ToDecibels(1f), 0.001f);
            Assert.AreEqual(-6.02f, AudioMix.ToDecibels(0.5f), 0.01f);
            Assert.AreEqual(AudioMix.SilentDb, AudioMix.ToDecibels(0f));
            Assert.AreEqual(AudioMix.SilentDb, AudioMix.ToDecibels(float.NaN));
            Assert.AreEqual(0f, AudioMix.ToDecibels(3f));
        }

        [Test]
        public void FaderDb_AddsTheTrimButStaysSilentAtZero()
        {
            Assert.AreEqual(AudioMix.TrimDb(AudioBus.Ambience), AudioMix.FaderDb(AudioBus.Ambience, 1f), 0.001f);
            Assert.AreEqual(AudioMix.SilentDb, AudioMix.FaderDb(AudioBus.Ambience, 0f));
            Assert.Less(AudioMix.TrimDb(AudioBus.Ambience), AudioMix.TrimDb(AudioBus.Creatures));
        }

        [Test]
        public void SliderFor_ReadsEachGroupsOwnSetting()
        {
            PlayerSettings settings = PlayerSettings.CreateDefault();
            settings.Edit(s =>
            {
                s.MasterVolume = 0.9f;
                s.AmbienceVolume = 0.3f;
                s.CreatureVolume = 0.4f;
                s.SfxVolume = 0.5f;
            });
            Assert.AreEqual(0.9f, AudioMix.SliderFor(AudioBus.Master, settings), 0.0001f);
            Assert.AreEqual(0.3f, AudioMix.SliderFor(AudioBus.Ambience, settings), 0.0001f);
            Assert.AreEqual(0.4f, AudioMix.SliderFor(AudioBus.Creatures, settings), 0.0001f);
            Assert.AreEqual(0.5f, AudioMix.SliderFor(AudioBus.Effects, settings), 0.0001f);
            Assert.AreEqual(0.5f, AudioMix.SliderFor(AudioBus.UI, settings), 0.0001f);
            Assert.AreEqual("CreaturesVolume", AudioMix.ParameterFor(AudioBus.Creatures));
        }

        [Test]
        public void WingBuzz_RisesWithSpeed()
        {
            Assert.AreEqual(WingBuzzTuning.MinPitch, WingBuzzTuning.Pitch(0f), 0.0001f);
            Assert.AreEqual(WingBuzzTuning.MaxPitch, WingBuzzTuning.Pitch(100f), 0.0001f);
            Assert.Less(WingBuzzTuning.Volume(1f, false), WingBuzzTuning.Volume(15f, false));
            Assert.Greater(WingBuzzTuning.Volume(0f, false), 0f, "a hovering dragonfly still flaps");
        }

        [Test]
        public void WingBuzz_OwnWingsAreFarQuieterThanOthers()
        {
            Assert.Less(WingBuzzTuning.Volume(20f, true), WingBuzzTuning.Volume(20f, false) * 0.3f);
        }

        [Test]
        public void WingBuzz_FalloffIsSteepAndEndsInRange()
        {
            Assert.AreEqual(1f, WingBuzzTuning.Falloff(0.5f));
            Assert.Less(WingBuzzTuning.Falloff(3f), 0.4f);
            Assert.Less(WingBuzzTuning.Falloff(6f), 0.15f);
            Assert.AreEqual(0f, WingBuzzTuning.Falloff(WingBuzzTuning.AudibleRange));
            float last = 1f;
            for (float d = 0f; d <= WingBuzzTuning.AudibleRange; d += 0.5f)
            {
                float f = WingBuzzTuning.Falloff(d);
                Assert.LessOrEqual(f, last + 1e-6f, "falloff never rises with distance");
                last = f;
            }
        }
    }
}
