namespace DragonflyHunter.Core
{
    /// <summary>
    /// The <c>kind</c> strings written to a session file, one JSON object per line.
    /// <see cref="PlaytestStats"/> reads these back, so renaming one is a log-format change.
    /// </summary>
    public static class SessionEventKind
    {
        public const string SessionStart = "session_start";
        public const string SaveLoad = "save_load";
        public const string SpeciesPicked = "species_picked";
        public const string LifeStart = "life_start";
        public const string Kill = "kill";
        public const string LifeEnd = "life_end";
        public const string Disconnect = "disconnect";
        public const string Rejoin = "rejoin";
        public const string Fps = "fps";
        public const string SessionEnd = "session_end";
    }
}
