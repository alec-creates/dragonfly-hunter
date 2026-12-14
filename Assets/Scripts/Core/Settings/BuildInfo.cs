using System;
using System.Globalization;
using System.Text;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Edition, version, optional commit, and optional build time for the corner label and for bug reports.
    /// The menu passes <c>Application.version</c> and whatever commit the build stamped; this type does not read Unity.
    /// </summary>
    public sealed class BuildInfo : IEquatable<BuildInfo>
    {
        public const string FirstEditionName = "First Edition";

        private BuildInfo(string edition, string version, string commit, DateTime? builtAtUtc)
        {
            Edition = edition;
            Version = version;
            Commit = commit;
            BuiltAtUtc = builtAtUtc;
        }

        public string Edition { get; }

        /// <summary>Version with a single leading v removed when it sits in front of a digit, so "v0.1.3" is stored as "0.1.3".</summary>
        public string Version { get; }

        public string Commit { get; }

        public DateTime? BuiltAtUtc { get; }

        /// <summary>Corner label. A long hexadecimal commit is shortened to seven characters.</summary>
        public string DisplayLabel => Format(ShortCommit);

        /// <summary>One line for a bug report: full commit, and the UTC build time when it was supplied.</summary>
        public string BugReportLabel
        {
            get
            {
                string label = Format(Commit);
                if (BuiltAtUtc == null) return label;
                return label + " built " + BuiltAtUtc.Value.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture);
            }
        }

        /// <summary>Seven-character hexadecimal prefix when the commit is longer than that. Otherwise the commit unchanged.</summary>
        public string ShortCommit
        {
            get
            {
                if (Commit.Length > 7 && IsHex(Commit)) return Commit.Substring(0, 7);
                return Commit;
            }
        }

        public static BuildInfo Create(string edition, string version, string commit = null, DateTime? builtAtUtc = null)
        {
            return new BuildInfo(
                CleanToken(edition),
                NormalizeVersion(version),
                CleanToken(commit),
                NormalizeTime(builtAtUtc));
        }

        public static BuildInfo FirstEdition(string version, string commit = null, DateTime? builtAtUtc = null) =>
            Create(FirstEditionName, version, commit, builtAtUtc);

        public BuildCompatibility CompareWith(BuildInfo host) => BuildCompatibility.Check(this, host);

        public bool Equals(BuildInfo other)
        {
            if (other == null) return false;
            return Edition == other.Edition
                && Version == other.Version
                && string.Equals(Commit, other.Commit, StringComparison.OrdinalIgnoreCase)
                && BuiltAtUtc == other.BuiltAtUtc;
        }

        public override bool Equals(object obj) => Equals(obj as BuildInfo);

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = 17;
                hash = (hash * 31) + Edition.GetHashCode();
                hash = (hash * 31) + Version.GetHashCode();
                hash = (hash * 31) + StringComparer.OrdinalIgnoreCase.GetHashCode(Commit);
                hash = (hash * 31) + (BuiltAtUtc == null ? 0 : BuiltAtUtc.GetHashCode());
                return hash;
            }
        }

        public override string ToString() => DisplayLabel;

        private string Format(string commit)
        {
            string versionPart = Version.Length == 0 ? "" : "v" + Version;
            string head;
            if (Edition.Length == 0 && versionPart.Length == 0) head = "unknown build";
            else if (Edition.Length == 0) head = versionPart;
            else if (versionPart.Length == 0) head = Edition;
            else head = Edition + " " + versionPart;
            if (commit.Length == 0) return head;
            return head + " (" + commit + ")";
        }

        private static string NormalizeVersion(string version)
        {
            string cleaned = CleanToken(version);
            if (cleaned.Length >= 2 && (cleaned[0] == 'v' || cleaned[0] == 'V') && char.IsDigit(cleaned[1]))
                cleaned = cleaned.Substring(1);
            string[] parts = cleaned.Split('.');
            bool allNumeric = cleaned.Length > 0;
            var canonical = new string[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].Length == 0 || !ulong.TryParse(parts[i], NumberStyles.None, CultureInfo.InvariantCulture, out ulong number))
                {
                    allNumeric = false;
                    break;
                }
                canonical[i] = number.ToString(CultureInfo.InvariantCulture);
            }
            if (!allNumeric) return cleaned;
            return string.Join(".", canonical);
        }

        private static string CleanToken(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "";
            string trimmed = value.Trim();
            bool dirty = false;
            for (int i = 0; i < trimmed.Length; i++)
            {
                if (char.IsControl(trimmed[i]))
                {
                    dirty = true;
                    break;
                }
            }
            if (!dirty) return trimmed;
            var builder = new StringBuilder(trimmed.Length);
            for (int i = 0; i < trimmed.Length; i++)
            {
                if (!char.IsControl(trimmed[i])) builder.Append(trimmed[i]);
            }
            return builder.ToString().Trim();
        }

        private static DateTime? NormalizeTime(DateTime? value)
        {
            if (value == null) return null;
            DateTime time = value.Value;
            if (time.Kind == DateTimeKind.Local) return time.ToUniversalTime();
            if (time.Kind == DateTimeKind.Unspecified) return DateTime.SpecifyKind(time, DateTimeKind.Utc);
            return time;
        }

        internal static bool IsHex(string value)
        {
            if (value.Length == 0) return false;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                bool digit = c >= '0' && c <= '9';
                bool lower = c >= 'a' && c <= 'f';
                bool upper = c >= 'A' && c <= 'F';
                if (!digit && !lower && !upper) return false;
            }
            return true;
        }
    }
}
