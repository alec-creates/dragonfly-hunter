using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Inputs for one bug report. The system summary is already a string: Core does not call <c>SystemInfo</c>.
    /// The player note is optional. Both are capped when the bundle is written.
    /// </summary>
    public sealed class FeedbackRequest
    {
        public FeedbackRequest(
            string logsRoot,
            string streamingAssetsDirectory,
            string systemSummary,
            string playerNote,
            DateTime utcNow)
        {
            if (string.IsNullOrWhiteSpace(logsRoot))
                throw new ArgumentException("A logs root is required.", nameof(logsRoot));
            LogsRoot = logsRoot;
            StreamingAssetsDirectory = streamingAssetsDirectory ?? "";
            SystemSummary = systemSummary ?? "";
            PlayerNote = playerNote ?? "";
            UtcNow = Normalize(utcNow);
        }

        public string LogsRoot { get; }
        public string StreamingAssetsDirectory { get; }
        public string SystemSummary { get; }
        public string PlayerNote { get; }
        public DateTime UtcNow { get; }

        private static DateTime Normalize(DateTime value)
        {
            if (value.Kind == DateTimeKind.Local) return value.ToUniversalTime();
            if (value.Kind == DateTimeKind.Unspecified) return DateTime.SpecifyKind(value, DateTimeKind.Utc);
            return value;
        }
    }
}
