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

        /// <summary>Public session property holding <see cref="NetworkBuild.LocalTag"/>, so players only ever meet matching builds.</summary>
        public const string BuildVersionKey = "build";

        /// <summary>Public session property holding the session type (marsh or arena), so Quick Play and the browser keep them apart.</summary>
        public const string ModeKey = "mode";

        /// <summary>How many marshes the browser lists per refresh.</summary>
        public const int BrowseCount = 20;

        /// <summary>Minimum gap between browser refreshes, to stay well inside Lobby's query rate limit.</summary>
        public static readonly TimeSpan BrowseCooldown = TimeSpan.FromSeconds(2);

        /// <summary>How long Quick Play looks for an open marsh before hosting a new one.</summary>
        public static readonly TimeSpan QuickPlayTimeout = TimeSpan.FromSeconds(5);

        /// <summary>Proximity voice: beyond this many metres another player cannot be heard at all.</summary>
        public const int VoiceAudibleDistance = 40;

        /// <summary>Proximity voice: within this many metres a voice plays at full volume.</summary>
        public const int VoiceConversationalDistance = 6;

        /// <summary>Proximity voice: how sharply voices fade between the two distances (1 is Vivox's default).</summary>
        public const float VoiceFadeIntensity = 1f;

        /// <summary>Seconds between voice position updates (about four a second).</summary>
        public const float VoicePositionInterval = 0.25f;
    }
}
