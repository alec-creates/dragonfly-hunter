using System;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Tuning for online marsh sessions (Lobby + Relay through Multiplayer Services). Kept in one place so
    /// player limits and query pacing change without touching the session code.
    /// </summary>
    public static class MarshSessionConfig
    {
        /// <summary>Players one marsh holds, the host included. NPC bugs never count toward it.</summary>
        public const int MaxPlayers = 12;

        /// <summary>Sideways gap between player spawn points so new bugs never start inside each other.</summary>
        public const float SpawnSpacing = 3f;

        /// <summary>Session type: Multiplayer Services tracks one active session per type on each machine.</summary>
        public const string SessionType = "marsh";

        /// <summary>Public session property holding the build version, so players only ever meet matching builds.</summary>
        public const string BuildVersionKey = "build";

        /// <summary>How many marshes the browser lists per refresh.</summary>
        public const int BrowseCount = 20;

        /// <summary>Minimum gap between browser refreshes, to stay well inside Lobby's query rate limit.</summary>
        public static readonly TimeSpan BrowseCooldown = TimeSpan.FromSeconds(2);

        /// <summary>How long Quick Play looks for an open marsh before hosting a new one.</summary>
        public static readonly TimeSpan QuickPlayTimeout = TimeSpan.FromSeconds(5);
    }
}
