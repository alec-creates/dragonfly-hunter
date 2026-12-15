using UnityEngine;
using UnityEngine.Audio;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The game's mixer (Assets/Resources/Audio/GameMixer.mixer, made by Dragonfly Hunter > Build Audio Mixer):
    /// Master with Music, Ambience, Creatures, Effects and UI under it. <see cref="Route"/> sends a source to a
    /// group; <see cref="ApplyVolumes"/> sets each group's fader from the settings sliders and the
    /// <see cref="AudioMix"/> balance. Without the mixer asset everything plays straight to the listener and the
    /// master and effects sliders fall back to the listener volume.
    /// </summary>
    public static class GameAudio
    {
        public const string MixerResource = "Audio/GameMixer";

        private static readonly AudioBus[] Buses =
            { AudioBus.Master, AudioBus.Music, AudioBus.Ambience, AudioBus.Creatures, AudioBus.Effects, AudioBus.UI };

        private static AudioMixer mixer;
        private static AudioMixerGroup[] groups;
        private static bool loaded;
        private static bool warned;

        /// <summary>The mixer asset, or null if it has not been built.</summary>
        public static AudioMixer Mixer
        {
            get
            {
                Load();
                return mixer;
            }
        }

        public static AudioMixerGroup Group(AudioBus bus)
        {
            Load();
            int index = (int)bus;
            return groups != null && index >= 0 && index < groups.Length ? groups[index] : null;
        }

        /// <summary>Sends <paramref name="source"/> to the group for <paramref name="bus"/>.</summary>
        public static void Route(AudioSource source, AudioBus bus)
        {
            if (source == null) return;
            AudioMixerGroup group = Group(bus);
            if (group != null) source.outputAudioMixerGroup = group;
        }

        /// <summary>Sets every group's fader from <paramref name="settings"/>.</summary>
        public static void ApplyVolumes(PlayerSettings settings)
        {
            if (settings == null) return;
            Load();
            if (mixer == null)
            {
                AudioListener.volume = settings.EffectiveSfxVolume;
                return;
            }
            AudioListener.volume = 1f;
            for (int i = 0; i < Buses.Length; i++)
            {
                AudioBus bus = Buses[i];
                float db = AudioMix.FaderDb(bus, AudioMix.SliderFor(bus, settings));
                if (!mixer.SetFloat(AudioMix.ParameterFor(bus), db) && !warned)
                {
                    warned = true;
                    Debug.LogWarning("GameAudio: the mixer has no exposed parameter " + AudioMix.ParameterFor(bus)
                        + ". Rebuild it with Dragonfly Hunter > Build Audio Mixer.");
                }
            }
        }

        private static void Load()
        {
            if (loaded && (mixer != null || !Application.isPlaying)) return;
            loaded = true;
            mixer = Resources.Load<AudioMixer>(MixerResource);
            groups = new AudioMixerGroup[Buses.Length];
            if (mixer == null)
            {
                if (!warned && Application.isPlaying)
                {
                    warned = true;
                    Debug.LogWarning("GameAudio: no mixer at Resources/" + MixerResource
                        + ". Build it with Dragonfly Hunter > Build Audio Mixer; sounds play unmixed until then.");
                }
                return;
            }
            AudioMixerGroup[] all = mixer.FindMatchingGroups(string.Empty);
            for (int i = 0; i < Buses.Length; i++)
            {
                string name = Buses[i].ToString();
                for (int g = 0; g < all.Length; g++)
                {
                    if (all[g] != null && all[g].name == name)
                    {
                        groups[i] = all[g];
                        break;
                    }
                }
            }
        }
    }
}
