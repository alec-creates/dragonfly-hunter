using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The release stamp from <c>StreamingAssets/build-info.json</c> (see RELEASING.md).
    /// A missing or unreadable file is <see cref="Missing"/>; session start still proceeds.
    /// <see cref="PlaytestVersion"/> prefers <c>playerVersion</c>, which is what <c>Application.version</c> was stamped with.
    /// </summary>
    public sealed class BuildStamp
    {
        public const int MaxFileBytes = 16 * 1024;
        private const int MaxToken = 200;

        public static readonly BuildStamp Missing = new BuildStamp(false, "", "", "", "", false, "");

        private BuildStamp(
            bool found,
            string version,
            string playerVersion,
            string commit,
            string label,
            bool development,
            string builtAtUtc)
        {
            Found = found;
            Version = version;
            PlayerVersion = playerVersion;
            Commit = commit;
            Label = label;
            Development = development;
            BuiltAtUtc = builtAtUtc;
        }

        public bool Found { get; }
        public string Version { get; }
        public string PlayerVersion { get; }
        public string Commit { get; }
        public string Label { get; }
        public bool Development { get; }
        public string BuiltAtUtc { get; }

        public string PlaytestVersion => PlayerVersion.Length > 0 ? PlayerVersion : Version;

        public static BuildStamp ReadFile(string path)
        {
            DiagnosticFiles.Status status = DiagnosticFiles.TryRead(path, MaxFileBytes, out string text);
            if (status != DiagnosticFiles.Status.Found) return Missing;
            return Parse(text);
        }

        public static BuildStamp Parse(string json)
        {
            if (!DiagnosticJson.TryParse(json, out DiagnosticJson.Document document)) return Missing;

            string version = Token(document, "version");
            string playerVersion = Token(document, "playerVersion");
            string commit = Token(document, "commit");
            string label = Token(document, "label");
            string builtAtUtc = Token(document, "builtAtUtc");
            bool development = false;
            bool sawDevelopment = document.TryGetBool("development", out development);
            bool sawKnown = version.Length > 0 || playerVersion.Length > 0 || commit.Length > 0
                || label.Length > 0 || builtAtUtc.Length > 0 || sawDevelopment;
            if (!sawKnown) return Missing;

            return new BuildStamp(true, version, playerVersion, commit, label, development, builtAtUtc);
        }

        private static string Token(DiagnosticJson.Document document, string key)
        {
            if (!document.TryGetString(key, out string value) || string.IsNullOrEmpty(value)) return "";
            var cleaned = new System.Text.StringBuilder(Math.Min(value.Length, MaxToken));
            for (int i = 0; i < value.Length && cleaned.Length < MaxToken; i++)
            {
                if (!char.IsControl(value[i])) cleaned.Append(value[i]);
            }
            return cleaned.ToString().Trim();
        }
    }
}
