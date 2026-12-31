using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Which builds can play together online: the same game version and the same <see cref="ProtocolRevision"/>. Everything
    /// that advertises, filters or checks a build online (published sessions, Quick Play, the browser, and connection
    /// approval in the marsh and the Arena) uses <see cref="LocalTag"/>, so they cannot disagree.
    /// </summary>
    public static class NetworkBuild
    {
        /// <summary>
        /// Raise this whenever a named message, RPC, NetworkVariable or networked prefab changes shape. Two builds of one
        /// game version can differ here, and would otherwise misread each other's data.
        /// </summary>
        public const int ProtocolRevision = 3;

        private const string Separator = "+net";

        /// <summary>This build's tag, such as "0.1.0+net2".</summary>
        public static string LocalTag => TagFor(Application.version, ProtocolRevision);

        public static string TagFor(string gameVersion, int protocolRevision) => (gameVersion ?? "") + Separator + protocolRevision;

        /// <summary>True when both tags name the same game version and protocol. A tag without a protocol (an older build) never matches one with it.</summary>
        public static bool Matches(string local, string theirs) =>
            !string.IsNullOrEmpty(local) && string.Equals(local, theirs, StringComparison.Ordinal);

        /// <summary>Why the host of <paramref name="place"/> ("marsh", "arena") turned a build away, for the player to read.</summary>
        public static string RefusalReason(string place, string host, string theirs) =>
            "This " + place + " runs game version " + Readable(host) + " and you have " + Readable(theirs) + ". Update to join.";

        /// <summary>"0.1.0 (network 2)" for "0.1.0+net2". A tag from a build without one is shown as it came.</summary>
        private static string Readable(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return "unknown";
            int split = tag.LastIndexOf(Separator, StringComparison.Ordinal);
            return split < 0 ? tag : tag.Substring(0, split) + " (network " + tag.Substring(split + Separator.Length) + ")";
        }
    }
}
