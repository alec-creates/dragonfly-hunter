namespace DragonflyHunter.Core
{
    /// <summary>
    /// JSON keys on a session line. Kept as constants so the writer and <see cref="PlaytestStats"/> cannot drift.
    /// </summary>
    public static class SessionEventFields
    {
        public const string Time = "t";
        public const string Kind = "kind";
        public const string SessionId = "sessionId";
        public const string Role = "role";
        public const string BuildFound = "buildFound";
        public const string BuildVersion = "buildVersion";
        public const string BuildLabel = "buildLabel";
        public const string BuildCommit = "buildCommit";
        public const string Development = "development";
        public const string Species = "species";
        public const string LifeId = "lifeId";
        public const string SecondsAlive = "secondsAlive";
        public const string Cause = "cause";
        public const string WasPlayer = "wasPlayer";
        public const string IsComplete = "isComplete";
        public const string HasKiller = "hasKiller";
        public const string KillerSpecies = "killerSpecies";
        public const string KillerWasPlayer = "killerWasPlayer";
        public const string KillerLineageId = "killerLineageId";
        public const string VictimSpecies = "victimSpecies";
        public const string VictimWasPlayer = "victimWasPlayer";
        public const string EcoPoints = "ecoPoints";
        public const string BankAtDeath = "bankAtDeath";
        public const string AlreadyBanked = "alreadyBanked";
        public const string RecapTotal = "recapTotal";
        public const string NpcPreyEaten = "npcPreyEaten";
        public const string PlayerPreyEaten = "playerPreyEaten";
        public const string PvpKills = "pvpKills";
        public const string AverageFps = "averageFps";
        public const string FpsSamples = "fpsSamples";
        public const string Reason = "reason";
        public const string SaveStatus = "saveStatus";
        public const string SaveVersion = "saveVersion";
        public const string Detail = "detail";
    }
}
