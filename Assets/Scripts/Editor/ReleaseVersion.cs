using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// MAJOR.MINOR.PATCH values in <c>tools/version.txt</c>, the only number a release edits.
    /// The Windows build copies it into <c>Application.version</c> and <c>build-info.json</c>.
    /// <c>tools/release.ps1</c> parses and bumps with the same rules; keep the two in step.
    /// Parse and bump tests are a follow-up for an editor test assembly that can see this
    /// default Editor assembly. <c>DragonflyHunter.Tests.EditMode</c> is constrained to
    /// <c>DRAGONFLY_CORE_ASMDEF</c> and does not reference Editor scripts.
    /// </summary>
    public static class ReleaseVersion
    {
        public const int MaxPart = 999999999;

        static readonly UTF8Encoding Utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        public readonly struct Number
        {
            public readonly int Major;
            public readonly int Minor;
            public readonly int Patch;

            public Number(int major, int minor, int patch)
            {
                if (major < 0 || minor < 0 || patch < 0 || major > MaxPart || minor > MaxPart || patch > MaxPart)
                    throw new ArgumentOutOfRangeException("version", "Version components must be 0 through 999999999.");
                Major = major;
                Minor = minor;
                Patch = patch;
            }

            public override string ToString()
            {
                return Major.ToString(CultureInfo.InvariantCulture)
                    + "." + Minor.ToString(CultureInfo.InvariantCulture)
                    + "." + Patch.ToString(CultureInfo.InvariantCulture);
            }
        }

        public enum Part
        {
            Patch,
            Minor,
            Major,
        }

        public static bool TryParse(string text, out Number version)
        {
            version = default;
            if (string.IsNullOrWhiteSpace(text))
                return false;

            text = text.Trim();
            if (text.Length > 0 && text[0] == '\uFEFF')
                text = text.Substring(1).Trim();

            string[] parts = text.Split('.');
            if (parts.Length != 3)
                return false;
            if (!TryPart(parts[0], out int major) || !TryPart(parts[1], out int minor) || !TryPart(parts[2], out int patch))
                return false;

            version = new Number(major, minor, patch);
            return true;
        }

        public static Number Parse(string text)
        {
            if (!TryParse(text, out Number version))
                throw new FormatException(
                    "Version must be MAJOR.MINOR.PATCH with no leading zeros, for example 0.1.0. Found: '" +
                    (text == null ? "" : text.Trim()) + "'.");
            return version;
        }

        public static Number Bump(Number version, Part part)
        {
            switch (part)
            {
                case Part.Major:
                    return new Number(Next(version.Major), 0, 0);
                case Part.Minor:
                    return new Number(version.Major, Next(version.Minor), 0);
                case Part.Patch:
                    return new Number(version.Major, version.Minor, Next(version.Patch));
                default:
                    throw new ArgumentOutOfRangeException(nameof(part), part, "Unknown version part.");
            }
        }

        /// <summary>What matchmaking stores in <c>Application.version</c>. Development players get a <c>-dev</c> suffix so they do not join a release marsh.</summary>
        public static string PlayerVersion(Number version, bool development)
        {
            return development ? version.ToString() + "-dev" : version.ToString();
        }

        /// <summary>Text to show a player. Commit and dirty state sit in semver build metadata, after <c>+</c>.</summary>
        public static string Label(Number version, bool development, string commit, bool dirty)
        {
            string player = PlayerVersion(version, development);
            if (string.IsNullOrEmpty(commit) && !dirty)
                return player;

            var suffix = new StringBuilder();
            if (!string.IsNullOrEmpty(commit))
                suffix.Append(commit);
            if (dirty)
            {
                if (suffix.Length > 0)
                    suffix.Append('.');
                suffix.Append("dirty");
            }
            return player + "+" + suffix.ToString();
        }

        /// <summary>Folder name for <c>Builds/Windows</c>. Hyphens only, so the path stays easy to pass to butler.</summary>
        public static string FolderName(Number version, bool development, string commit, bool dirty)
        {
            var name = new StringBuilder(PlayerVersion(version, development));
            if (!string.IsNullOrEmpty(commit))
            {
                name.Append('-');
                name.Append(commit);
            }
            if (dirty)
                name.Append("-dirty");
            return name.ToString();
        }

        public static bool IsGitHash(string text)
        {
            if (string.IsNullOrEmpty(text) || text.Length < 7 || text.Length > 40)
                return false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                bool digit = c >= '0' && c <= '9';
                bool lower = c >= 'a' && c <= 'f';
                if (!digit && !lower)
                    return false;
            }
            return true;
        }

        public static Number ReadFile(string path)
        {
            if (string.IsNullOrEmpty(path))
                throw new ArgumentException("Version file path is empty.", nameof(path));
            if (!File.Exists(path))
                throw new FileNotFoundException(
                    "Version file not found: " + path + ". Create it with one line, for example 0.1.0.",
                    path);

            string text = File.ReadAllText(path);
            if (!TryParse(text, out Number version))
                throw new FormatException(
                    "Version file must contain MAJOR.MINOR.PATCH with no leading zeros, for example 0.1.0. Found: '" +
                    text.Trim() + "'.");
            return version;
        }

        public static void WriteFile(string path, Number version)
        {
            if (string.IsNullOrEmpty(path))
                throw new ArgumentException("Version file path is empty.", nameof(path));
            string directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory))
                Directory.CreateDirectory(directory);
            // LF and no BOM, so the PowerShell script and git see one canonical line.
            File.WriteAllText(path, version.ToString() + "\n", Utf8);
        }

        static bool TryPart(string text, out int value)
        {
            value = 0;
            if (text.Length == 0 || text.Length > 9)
                return false;
            if (text.Length > 1 && text[0] == '0')
                return false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c < '0' || c > '9')
                    return false;
            }
            return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out value);
        }

        static int Next(int value)
        {
            if (value >= MaxPart)
                throw new OverflowException("Version component cannot go past 999999999.");
            return value + 1;
        }
    }
}
