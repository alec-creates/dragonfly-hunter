namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Tuning for online Arena matches. They run over the same Lobby + Relay sessions as marshes, under their own
    /// session type and mode, so Quick Play never mixes a marsh player into an arena or the other way round.
    /// </summary>
    public static class ArenaSessionConfig
    {
        /// <summary>Players one arena holds, the host included.</summary>
        public const int MaxPlayers = 8;

        /// <summary>Session type and mode value for arena sessions.</summary>
        public const string SessionType = "arena";

        /// <summary>Name prefix the browser shows, with a random number after it.</summary>
        public const string NamePrefix = "Arena";

        /// <summary>How often, in seconds, the host sends the match state to everyone (also on every change).</summary>
        public const float StateInterval = 0.2f;

        /// <summary>Seconds an eliminated bug stays in view, so its last hit can play, before the host removes it.</summary>
        public const float BodyLingerSeconds = 0.8f;
    }
}
