using System.IO;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// The one <see cref="PlayerSettingsRepository"/> the game keeps, loaded from
    /// <c>persistentDataPath/player-settings.json</c> the first time anything asks for it.
    /// Assigning a property on <see cref="Current"/> saves at once; <see cref="SettingsApplier"/> pushes the
    /// values into audio, look and camera, and the marsh menu feeds the voice options to proximity voice.
    /// </summary>
    public static class GameSettings
    {
        // Proximity voice kept open mic in PlayerPrefs before the settings file existed.
        private const string LegacyOpenMicPref = "voice.openMic";

        private static PlayerSettingsRepository repository;

        public static PlayerSettingsRepository Repository => repository ??= Load();

        public static PlayerSettings Current => Repository.Current;

        public static string FilePath => Path.Combine(Application.persistentDataPath, PlayerSettings.FileName);

        // Domain reload is off in this project, so statics outlive a play session: read the file again each time.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => repository = null;

        private static PlayerSettingsRepository Load()
        {
            PlayerSettingsRepository loaded = PlayerSettingsRepository.Load(new FileSettingsStore(FilePath));
            if (loaded.Status == PlayerSettingsRepository.LoadStatus.Missing && PlayerPrefs.GetInt(LegacyOpenMicPref, 0) == 1)
                loaded.Current.VoiceMode = VoiceMode.OpenMic;
            return loaded;
        }
    }
}
