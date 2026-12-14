using DragonflyHunter.Core;

namespace DragonflyHunter.Tests.EditMode
{
    internal static class PvpFixtures
    {
        public static readonly PvpCombatConfig Config = PvpCombatConfig.CreateDefault();
        public static readonly LifeScoreConfig Scores = LifeScoreConfig.CreateDefault();

        public static BugCombatant Ready(
            SpeciesId species,
            LifeStageId stage,
            int id,
            bool isPlayer = true,
            int lineageId = 0,
            int instar = 0)
        {
            return BugCombatant.Hatch(id, lineageId, species, stage, isPlayer, Config, instar)
                .WithSpawnProtection(0f);
        }

        public static BugCombatant Dragonfly(int id = 1, bool isPlayer = true, int lineage = 0, int instar = 0)
        {
            return Ready(SpeciesId.Dragonfly, LifeStageId.Adult, id, isPlayer, lineage, instar);
        }

        public static BugCombatant Nymph(int id = 2, bool isPlayer = true, int lineage = 0, int instar = 0)
        {
            return Ready(SpeciesId.Dragonfly, LifeStageId.Nymph, id, isPlayer, lineage, instar);
        }

        public static BugCombatant Moth(int id = 3, bool isPlayer = true, int lineage = 0)
        {
            return Ready(SpeciesId.Moth, LifeStageId.Adult, id, isPlayer, lineage, 0);
        }

        public static BugCombatant Mantis(int id = 4, bool ambush = false, int lineage = 0)
        {
            BugCombatant bug = Ready(SpeciesId.PrayingMantis, LifeStageId.Adult, id, true, lineage, 0);
            return ambush ? bug.WithAmbushReady(true) : bug;
        }

        public static BugStrikeResult Strike(in BugCombatant attacker, in BugCombatant defender, float distance = 1f, float roll = 1f)
        {
            return PvpStrikeRules.Resolve(attacker, defender, distance, roll, Config);
        }

        public static PvpCombatConfig WithAssistFraction(float fraction)
        {
            return new PvpCombatConfig(
                CopyTunings(),
                Config.SpawnProtectionSeconds,
                Config.InstarPower,
                Config.MinDamageMultiplier,
                Config.MaxDamageMultiplier,
                Config.BaseEscapeChance,
                Config.EscapeChancePerDisadvantage,
                Config.MaxEscapeChance,
                Config.PlayerHungerFraction,
                Config.NpcHungerFraction,
                Config.PlayerKillEcoPoints,
                Config.NpcKillEcoPoints,
                Config.AssistWindowSeconds,
                Config.AssistMinShare,
                fraction);
        }

        public static SpeciesCombatTuning[] CopyTunings()
        {
            SpeciesCombatTuning[] tunings = new SpeciesCombatTuning[SpeciesCatalog.Count];
            for (int i = 0; i < tunings.Length; i++)
                tunings[i] = Config.TuningFor((SpeciesId)i);
            return tunings;
        }
    }
}
