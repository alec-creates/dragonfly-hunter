using System;
using System.IO;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Where playtest files live under the folder the player already uses for saves.
    /// Pass <c>Application.persistentDataPath</c> in from a MonoBehaviour. This type does not read Unity,
    /// so EditMode tests can point it at a temp directory.
    /// </summary>
    public static class DiagnosticsLayout
    {
        public const string ProductFolderName = "DragonflyHunter";
        public const string DiagnosticsFolderName = "Diagnostics";
        public const string SessionsFolderName = "sessions";
        public const string ErrorsFileName = "errors.jsonl";
        public const string FeedbackFolderName = "feedback";
        public const string BuildInfoFileName = "build-info.json";

        public static string LogsRoot(string persistentDataPath)
        {
            if (string.IsNullOrWhiteSpace(persistentDataPath))
                throw new ArgumentException("A persistent data path is required.", nameof(persistentDataPath));
            return Path.Combine(persistentDataPath, ProductFolderName, DiagnosticsFolderName);
        }

        public static string SessionsFolder(string logsRoot) => Combine(logsRoot, SessionsFolderName);

        public static string ErrorsFile(string logsRoot) => Combine(logsRoot, ErrorsFileName);

        public static string FeedbackFolder(string logsRoot) => Combine(logsRoot, FeedbackFolderName);

        public static string BuildInfoFile(string streamingAssetsDirectory)
        {
            if (string.IsNullOrWhiteSpace(streamingAssetsDirectory)) return "";
            return Path.Combine(streamingAssetsDirectory, BuildInfoFileName);
        }

        private static string Combine(string logsRoot, string child)
        {
            if (string.IsNullOrWhiteSpace(logsRoot))
                throw new ArgumentException("A logs root is required.", nameof(logsRoot));
            return Path.Combine(logsRoot, child);
        }
    }
}
