using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Whether two builds can share a marsh, and whether they are the same build.
    /// <see cref="SharesRelease"/> matches the session filter, which compares the version string.
    /// <see cref="IsSameBuild"/> also requires both commits and treats a short hash as the same commit
    /// when it is a hexadecimal prefix of at least seven characters.
    /// </summary>
    public readonly struct BuildCompatibility
    {
        public enum Result
        {
            MissingInfo = 0,
            SameBuild = 1,
            VersionMatchedCommitMissing = 2,
            DifferentCommit = 3,
            DifferentVersion = 4,
            DifferentEdition = 5,
        }

        private readonly string summary;

        private BuildCompatibility(Result kind, string summary)
        {
            Kind = kind;
            this.summary = summary;
        }

        public Result Kind { get; }

        public bool IsSameBuild => Kind == Result.SameBuild;

        /// <summary>Same edition and version. The commits may differ or be absent. This is the marsh join check.</summary>
        public bool SharesRelease =>
            Kind == Result.SameBuild
            || Kind == Result.VersionMatchedCommitMissing
            || Kind == Result.DifferentCommit;

        public string Summary => summary ?? "Build info is missing.";

        public static BuildCompatibility Check(BuildInfo local, BuildInfo host)
        {
            if (local == null || host == null) return new BuildCompatibility(Result.MissingInfo, "Build info is missing.");
            if (!string.Equals(local.Edition, host.Edition, StringComparison.OrdinalIgnoreCase))
            {
                return new BuildCompatibility(
                    Result.DifferentEdition,
                    "Different edition: host is " + Quote(host.Edition) + ", this client is " + Quote(local.Edition) + ".");
            }
            if (local.Version.Length == 0 || host.Version.Length == 0)
                return new BuildCompatibility(Result.MissingInfo, "Build info is missing.");
            if (!VersionsMatch(local.Version, host.Version))
            {
                return new BuildCompatibility(
                    Result.DifferentVersion,
                    "Different version: host is v" + host.Version + ", this client is v" + local.Version + ".");
            }
            if (local.Commit.Length == 0 || host.Commit.Length == 0)
            {
                return new BuildCompatibility(
                    Result.VersionMatchedCommitMissing,
                    "Version v" + local.Version + " matches. A commit is missing, so this is not confirmed as the same build.");
            }
            if (!CommitsMatch(local.Commit, host.Commit))
            {
                return new BuildCompatibility(
                    Result.DifferentCommit,
                    "Different commit: host is " + host.Commit + ", this client is " + local.Commit + ".");
            }
            return new BuildCompatibility(Result.SameBuild, "Same build.");
        }

        private static string Quote(string value) => value.Length == 0 ? "(none)" : value;

        private static bool VersionsMatch(string local, string host)
        {
            if (string.Equals(local, host, StringComparison.OrdinalIgnoreCase)) return true;
            string[] left = local.Split('.');
            string[] right = host.Split('.');
            int count = left.Length > right.Length ? left.Length : right.Length;
            for (int i = 0; i < count; i++)
            {
                string a = i < left.Length ? left[i] : "0";
                string b = i < right.Length ? right[i] : "0";
                if (ulong.TryParse(a, out ulong aNumber) && ulong.TryParse(b, out ulong bNumber))
                {
                    if (aNumber != bNumber) return false;
                }
                else if (!string.Equals(a, b, StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }
            }
            return true;
        }

        internal static bool CommitsMatch(string local, string host)
        {
            if (string.IsNullOrEmpty(local) || string.IsNullOrEmpty(host)) return false;
            if (string.Equals(local, host, StringComparison.OrdinalIgnoreCase)) return true;
            string left = local.ToLowerInvariant();
            string right = host.ToLowerInvariant();
            string shorter = left.Length <= right.Length ? left : right;
            string longer = left.Length <= right.Length ? right : left;
            if (shorter.Length < 7) return false;
            if (!BuildInfo.IsHex(shorter) || !BuildInfo.IsHex(longer)) return false;
            return longer.StartsWith(shorter, StringComparison.Ordinal);
        }
    }
}
