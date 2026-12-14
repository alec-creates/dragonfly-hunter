namespace DragonflyHunter.Core
{
    /// <summary>
    /// Death-screen lines for one life. <see cref="BankAtDeath"/> is the only number to add to the account now.
    /// <see cref="AlreadyBanked"/> was paid when the bites and assists landed, and <see cref="RecapTotal"/> is the sum
    /// the screen shows. Adding <see cref="RecapTotal"/> would pay the hunts twice.
    /// </summary>
    public readonly struct LifeScoreBreakdown
    {
        public readonly int TimePoints;
        public readonly int StagePoints;
        public readonly int InstarPoints;
        public readonly int DamageDealtPoints;
        public readonly int DamageTakenPoints;
        public readonly int EggPoints;
        public readonly int NpcKillPoints;
        public readonly int PlayerKillPoints;
        public readonly int PvpKillPoints;
        public readonly int AssistPoints;
        public readonly int AlreadyBanked;
        public readonly int BankAtDeath;
        public readonly int RecapTotal;

        public LifeScoreBreakdown(
            int timePoints,
            int stagePoints,
            int instarPoints,
            int damageDealtPoints,
            int damageTakenPoints,
            int eggPoints,
            int npcKillPoints,
            int playerKillPoints,
            int pvpKillPoints,
            int assistPoints,
            int alreadyBanked,
            int bankAtDeath,
            int recapTotal)
        {
            TimePoints = timePoints;
            StagePoints = stagePoints;
            InstarPoints = instarPoints;
            DamageDealtPoints = damageDealtPoints;
            DamageTakenPoints = damageTakenPoints;
            EggPoints = eggPoints;
            NpcKillPoints = npcKillPoints;
            PlayerKillPoints = playerKillPoints;
            PvpKillPoints = pvpKillPoints;
            AssistPoints = assistPoints;
            AlreadyBanked = alreadyBanked;
            BankAtDeath = bankAtDeath;
            RecapTotal = recapTotal;
        }
    }
}
