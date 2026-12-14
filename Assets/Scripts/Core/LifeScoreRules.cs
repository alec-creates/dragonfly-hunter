using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Converts a <see cref="LifeRecord"/> into the death-screen breakdown.
    /// Dying does not delete what the life already earned. Cause of death is for the screen, not a tax.
    /// Stage points require the stage to exist on that species path, so a default Dragonfly record
    /// (stage left at Larva) does not collect the larva line.
    /// </summary>
    public static class LifeScoreRules
    {
        public static LifeScoreBreakdown Score(LifeRecord life, LifeScoreConfig config)
        {
            if (life == null) throw new ArgumentNullException(nameof(life));
            if (config == null) throw new ArgumentNullException(nameof(config));

            int timePoints = TimePoints(life.SecondsAlive, config);
            int stagePoints = 0;
            int instarPoints = 0;
            if (life.HasStage && SpeciesCatalog.HasLifeStage(life.Species, life.HighestStage))
            {
                stagePoints = config.PointsFor(life.HighestStage);
                instarPoints = Cap(Saturate(NonNegative(life.HighestInstar), config.PointsPerInstar), config.MaxInstarPoints);
            }

            int dealtPoints = Cap(Quotient(life.DamageDealt, config.DamageDealtPerPoint), config.MaxDamageDealtPoints);
            int takenPoints = Cap(Quotient(life.DamageTaken, config.DamageTakenPerPoint), config.MaxDamageTakenPoints);
            int eggs = NonNegative(life.EggsLaid);
            if (eggs > config.MaxCountedEggs) eggs = config.MaxCountedEggs;
            int eggPoints = Saturate(eggs, config.PointsPerEgg);

            int npc = NonNegative(life.NpcKillEcoPoints);
            int player = NonNegative(life.PlayerKillEcoPoints);
            int pvp = NonNegative(life.PvpKillEcoPoints);
            int assist = NonNegative(life.AssistEcoPoints);
            int already = ClampToInt((long)npc + player + pvp + assist);
            int bank = ClampToInt((long)timePoints + stagePoints + instarPoints + dealtPoints + takenPoints + eggPoints);
            int recap = ClampToInt((long)already + bank);

            return new LifeScoreBreakdown(
                timePoints,
                stagePoints,
                instarPoints,
                dealtPoints,
                takenPoints,
                eggPoints,
                npc,
                player,
                pvp,
                assist,
                already,
                bank,
                recap);
        }

        private static int TimePoints(float seconds, LifeScoreConfig config)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds <= 0f) return 0;
            if (!(config.SecondsPerPoint > 0f)) return 0;
            double raw = seconds / config.SecondsPerPoint;
            if (double.IsNaN(raw) || raw <= 0d) return 0;
            if (raw >= config.MaxTimePoints) return config.MaxTimePoints;
            return (int)raw;
        }

        private static int Quotient(float amount, float perPoint)
        {
            if (float.IsNaN(amount) || float.IsInfinity(amount) || amount <= 0f) return 0;
            if (!(perPoint > 0f)) return 0;
            double raw = amount / perPoint;
            if (double.IsNaN(raw) || raw <= 0d) return 0;
            if (raw >= int.MaxValue) return int.MaxValue;
            return (int)raw;
        }

        private static int NonNegative(int value) => value > 0 ? value : 0;

        private static int Cap(int value, int max)
        {
            if (value < 0) return 0;
            if (max < 0) return 0;
            return value > max ? max : value;
        }

        private static int Saturate(int count, int per)
        {
            if (count <= 0 || per <= 0) return 0;
            long raw = (long)count * per;
            if (raw > int.MaxValue) return int.MaxValue;
            return (int)raw;
        }

        private static int ClampToInt(long total)
        {
            if (total > int.MaxValue) return int.MaxValue;
            if (total < 0) return 0;
            return (int)total;
        }
    }
}
