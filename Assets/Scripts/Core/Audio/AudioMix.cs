using System;

namespace DragonflyHunter.Core
{
    /// <summary>The game's mixer groups. Every Unity sound goes to one of these (Vivox voice plays outside Unity audio).</summary>
    public enum AudioBus
    {
        Master,
        Music,
        /// <summary>The marsh's ambient bed: wind, water, insect and dusk choruses.</summary>
        Ambience,
        /// <summary>Other bugs and birds: wing buzz, calls.</summary>
        Creatures,
        /// <summary>The player's own sounds and game events: catches, bites, the player's own wings.</summary>
        Effects,
        /// <summary>Menu clicks.</summary>
        UI,
    }

    /// <summary>
    /// The mix, as plain numbers: each group's fixed trim (the balance between ambience, creatures and effects) and
    /// how a 0 to 1 settings slider becomes the group's fader in decibels. <see cref="GameAudio"/> applies it to the
    /// mixer asset.
    /// </summary>
    public static class AudioMix
    {
        /// <summary>The mixer's floor. A slider at 0 sits here, which Unity treats as silent.</summary>
        public const float SilentDb = -80f;

        /// <summary>Exposed mixer parameter for a group's fader. The mixer builder names them the same way.</summary>
        public static string ParameterFor(AudioBus bus) => bus + "Volume";

        /// <summary>
        /// The balance: fixed gain, in dB, on top of the player's slider. The ambient bed sits under the creatures,
        /// so nearby bugs read over it; menu clicks stay soft.
        /// </summary>
        public static float TrimDb(AudioBus bus)
        {
            switch (bus)
            {
                case AudioBus.Ambience: return -5f;
                case AudioBus.Creatures: return 0f;
                case AudioBus.Effects: return 0f;
                case AudioBus.UI: return -4f;
                default: return 0f;
            }
        }

        /// <summary>A linear 0 to 1 slider as decibels: 1 is 0 dB, 0.5 about -6 dB, 0 silent.</summary>
        public static float ToDecibels(float linear)
        {
            if (float.IsNaN(linear) || linear <= 0.0001f) return SilentDb;
            if (linear >= 1f) return 0f;
            return Math.Max(SilentDb, 20f * (float)Math.Log10(linear));
        }

        /// <summary>The fader value for a group: its slider in dB plus its trim, or silent when the slider is down.</summary>
        public static float FaderDb(AudioBus bus, float slider)
        {
            float db = ToDecibels(slider);
            if (db <= SilentDb) return SilentDb;
            return Math.Max(SilentDb, Math.Min(20f, db + TrimDb(bus)));
        }

        /// <summary>The slider that drives each group in <see cref="PlayerSettings"/>. Master has its own fader on top.</summary>
        public static float SliderFor(AudioBus bus, PlayerSettings settings)
        {
            if (settings == null) return 1f;
            switch (bus)
            {
                case AudioBus.Master: return settings.MasterVolume;
                case AudioBus.Music: return settings.MusicVolume;
                case AudioBus.Ambience: return settings.AmbienceVolume;
                case AudioBus.Creatures: return settings.CreatureVolume;
                case AudioBus.Effects: return settings.SfxVolume;
                case AudioBus.UI: return settings.SfxVolume;
                default: return 1f;
            }
        }
    }

    /// <summary>
    /// How a dragonfly's wings sound at a given speed: a slow hover is a soft, lower whirr, a dart a louder,
    /// higher one. Pure numbers so the curve can be tested; <c>WingBuzz</c> plays it.
    /// </summary>
    public static class WingBuzzTuning
    {
        /// <summary>Speeds, in m/s, at and above which the buzz is at its quietest and loudest.</summary>
        public const float HoverSpeed = 1.5f;
        public const float DartSpeed = 22f;

        public const float MinPitch = 0.86f;
        public const float MaxPitch = 1.24f;

        /// <summary>Hovering still flaps: the quietest the wings get, as a share of full volume.</summary>
        public const float HoverVolume = 0.45f;

        /// <summary>Another bug's wings at full speed and point-blank range.</summary>
        public const float OtherVolume = 0.32f;

        /// <summary>The player's own wings: barely there, so they never sit on top of the mix.</summary>
        public const float OwnVolume = 0.07f;

        /// <summary>Another bug's wings fall silent past this many metres.</summary>
        public const float AudibleRange = 14f;

        /// <summary>0 at a hover, 1 at a dart.</summary>
        public static float Effort(float speed)
        {
            if (float.IsNaN(speed) || speed <= HoverSpeed) return 0f;
            if (speed >= DartSpeed) return 1f;
            return (speed - HoverSpeed) / (DartSpeed - HoverSpeed);
        }

        public static float Pitch(float speed) => MinPitch + (MaxPitch - MinPitch) * Effort(speed);

        /// <summary>Volume before distance falloff.</summary>
        public static float Volume(float speed, bool own)
        {
            float level = own ? OwnVolume : OtherVolume;
            return level * (HoverVolume + (1f - HoverVolume) * Effort(speed));
        }

        /// <summary>
        /// Distance falloff as a share of full volume: steep, so wings are only heard close by. Full inside a metre,
        /// about a third at 3 m, a tenth at 6 m, silent at <see cref="AudibleRange"/>.
        /// </summary>
        public static float Falloff(float distance)
        {
            if (float.IsNaN(distance) || distance <= 1f) return 1f;
            if (distance >= AudibleRange) return 0f;
            float inverse = 1f / (1f + (distance - 1f) * 0.9f);
            float edge = 1f - (distance - 1f) / (AudibleRange - 1f);
            return inverse * edge;
        }
    }
}
