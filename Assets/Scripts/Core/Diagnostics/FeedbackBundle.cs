using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Copies the logs, the release stamp, a system summary, and an optional player note into one folder
    /// and a zip beside it. The summary is text the caller already built from <c>SystemInfo</c>; this type
    /// does not ask Unity. The folder is what a Report button opens. The zip is the same bytes, stored uncompressed.
    /// </summary>
    public static class FeedbackBundle
    {
        public const int MaxNoteChars = 4000;
        public const int MaxSummaryChars = 8000;
        public const string SystemFileName = "system.txt";
        public const string NoteFileName = "note.txt";
        public const string ManifestFileName = "manifest.json";

        public static FeedbackResult Create(FeedbackRequest request)
        {
            if (request == null) throw new ArgumentNullException(nameof(request));
            string folder = "";
            try
            {
                string parent = DiagnosticsLayout.FeedbackFolder(request.LogsRoot);
                Directory.CreateDirectory(parent);
                folder = UniqueChild(parent, Stamp(request.UtcNow));
                if (folder.Length == 0)
                    return new FeedbackResult(false, "", "", "Could not choose a feedback folder.");
                Directory.CreateDirectory(folder);

                var included = new List<string>();
                CopySessions(request.LogsRoot, folder, included);
                CopyOptional(
                    DiagnosticsLayout.ErrorsFile(request.LogsRoot),
                    Path.Combine(folder, DiagnosticsLayout.ErrorsFileName),
                    DiagnosticsLayout.ErrorsFileName,
                    included);
                CopyOptional(
                    DiagnosticsLayout.BuildInfoFile(request.StreamingAssetsDirectory),
                    Path.Combine(folder, DiagnosticsLayout.BuildInfoFileName),
                    DiagnosticsLayout.BuildInfoFileName,
                    included);

                string summary = Cap(request.SystemSummary, MaxSummaryChars, out bool summaryTruncated);
                WriteText(Path.Combine(folder, SystemFileName), summary);
                included.Add(SystemFileName);

                bool noteTruncated = false;
                if (!string.IsNullOrWhiteSpace(request.PlayerNote))
                {
                    string note = Cap(request.PlayerNote, MaxNoteChars, out noteTruncated);
                    WriteText(Path.Combine(folder, NoteFileName), note);
                    included.Add(NoteFileName);
                }

                WriteManifest(folder, request.UtcNow, included, summaryTruncated, noteTruncated);
                string zipPath = folder + ".zip";
                bool zipped = ZipStore.TryCreate(zipPath, folder, request.UtcNow);
                string detail = zipped
                    ? "Wrote the folder and the zip."
                    : "Wrote the folder. The zip could not be written.";
                return new FeedbackResult(true, folder, zipped ? zipPath : "", detail);
            }
            catch (Exception)
            {
                return new FeedbackResult(false, folder, "", "Could not write the feedback bundle.");
            }
        }

        private static void CopySessions(string logsRoot, string folder, List<string> included)
        {
            string source = DiagnosticsLayout.SessionsFolder(logsRoot);
            if (!Directory.Exists(source)) return;
            string[] files = Directory.GetFiles(source, "*.jsonl");
            Array.Sort(files, StringComparer.Ordinal);
            for (int i = 0; i < files.Length; i++)
            {
                string name = Path.GetFileName(files[i]);
                if (string.IsNullOrEmpty(name)) continue;
                string relative = DiagnosticsLayout.SessionsFolderName + "/" + name;
                string destination = Path.Combine(folder, DiagnosticsLayout.SessionsFolderName, name);
                if (DiagnosticFiles.TryCopy(files[i], destination)) included.Add(relative);
            }
        }

        private static void CopyOptional(string source, string destination, string relative, List<string> included)
        {
            if (source.Length == 0) return;
            if (DiagnosticFiles.TryCopy(source, destination)) included.Add(relative);
        }

        private static void WriteManifest(
            string folder,
            DateTime createdUtc,
            List<string> included,
            bool summaryTruncated,
            bool noteTruncated)
        {
            included.Add(ManifestFileName);
            var builder = new StringBuilder(256);
            DiagnosticJson.Begin(builder);
            DiagnosticJson.AddString(builder, "createdUtc", createdUtc.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));
            DiagnosticJson.AddBool(builder, "summaryTruncated", summaryTruncated);
            DiagnosticJson.AddBool(builder, "noteTruncated", noteTruncated);
            DiagnosticJson.AddStringArray(builder, "files", included);
            WriteText(Path.Combine(folder, ManifestFileName), DiagnosticJson.End(builder) + "\n");
        }

        private static void WriteText(string path, string text)
        {
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
            File.WriteAllText(path, text ?? "", DiagnosticFiles.Utf8);
        }

        private static string UniqueChild(string parent, string stamp)
        {
            for (int i = 0; i < 50; i++)
            {
                string name = i == 0 ? stamp : stamp + "-" + (i + 1).ToString(CultureInfo.InvariantCulture);
                string candidate = Path.Combine(parent, name);
                if (!Directory.Exists(candidate) && !File.Exists(candidate + ".zip")) return candidate;
            }
            return "";
        }

        private static string Stamp(DateTime utc) =>
            utc.ToString("yyyyMMdd'T'HHmmss'Z'", CultureInfo.InvariantCulture);

        private static string Cap(string value, int max, out bool truncated)
        {
            truncated = false;
            if (string.IsNullOrEmpty(value)) return "";
            var builder = new StringBuilder(Math.Min(value.Length, max + 16));
            for (int i = 0; i < value.Length; i++)
            {
                if (value[i] == '\0') continue;
                if (builder.Length >= max)
                {
                    truncated = true;
                    builder.Append("\n[truncated]");
                    return builder.ToString();
                }
                builder.Append(value[i]);
            }
            return builder.ToString();
        }
    }
}
