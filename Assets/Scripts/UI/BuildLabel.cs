using System;
using System.Globalization;
using System.IO;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// The player's build, read from <c>StreamingAssets/build-info.json</c>, which the release build writes into
    /// the player (RELEASING.md). Editor play mode has no such file, so it falls back to <c>Application.version</c>
    /// marked "editor".
    /// </summary>
    public static class BuildLabel
    {
        /// <summary>The fields of build-info.json this reads (JsonUtility fills public fields by name).</summary>
        [Serializable]
        private sealed class BuildInfoFile
        {
            public string version;
            public string playerVersion;
            public string commit;
            public string builtAtUtc;
        }

        public const string FileName = "build-info.json";
        public const string EditorCommit = "editor";

        public static string FilePath => Path.Combine(Application.streamingAssetsPath, FileName);

        /// <summary>Reads the stamped build, or the editor fallback when the file is missing or unreadable.</summary>
        public static BuildInfo Read()
        {
            try
            {
                string path = FilePath;
                if (File.Exists(path)) return Parse(File.ReadAllText(path));
            }
            catch (Exception e)
            {
                Debug.LogWarning("Could not read " + FileName + ": " + e.Message);
            }
            return BuildInfo.FirstEdition(Application.version, EditorCommit);
        }

        /// <summary>Turns build-info.json text into a build. Text that is not that file gives the editor fallback.</summary>
        public static BuildInfo Parse(string json)
        {
            BuildInfoFile file = null;
            try
            {
                file = JsonUtility.FromJson<BuildInfoFile>(json);
            }
            catch (ArgumentException)
            {
            }
            if (file == null) return BuildInfo.FirstEdition(Application.version, EditorCommit);

            string version = !string.IsNullOrEmpty(file.playerVersion) ? file.playerVersion
                : !string.IsNullOrEmpty(file.version) ? file.version
                : Application.version;
            string commit = file.commit;
            DateTime? built = null;
            if (DateTime.TryParse(file.builtAtUtc, CultureInfo.InvariantCulture,
                    DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out DateTime parsed))
                built = parsed;
            return BuildInfo.FirstEdition(version, commit, built);
        }
    }
}
