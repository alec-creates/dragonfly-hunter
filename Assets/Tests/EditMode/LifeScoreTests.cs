using System;
using System.Reflection;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class LifeScoreTests
    {
        [Test]
        public void AFinishedLifeBanksOnlyThePartThatWasNotAlreadyPaid()
        {
            LifeRecord life = new LifeRecord();
            life.Species = SpeciesId.Dragonfly;
            life.HasStage = true;
            life.HighestStage = LifeStageId.Adult;
            life.HighestInstar = 2;
            life.SecondsAlive = 36f;
            life.NpcKillEcoPoints = 8;
            life.PlayerKillEcoPoints = 14;
            life.PvpKillEcoPoints = 14;
            life.DamageDealt = 80f;
            life.DamageTaken = 50f;
            life.EggsLaid = 4;
            life.IsComplete = true;

            LifeScoreBreakdown score = LifeScoreRules.Score(life, LifeScoreConfig.CreateDefault());

            Assert.AreEqual(3, score.TimePoints);
            Assert.AreEqual(LifeScoreConfig.DefaultAdultPoints, score.StagePoints);
            Assert.AreEqual(2, score.InstarPoints);
            Assert.AreEqual(2, score.DamageDealtPoints);
            Assert.AreEqual(1, score.DamageTakenPoints);
            Assert.AreEqual(12, score.EggPoints);
            Assert.AreEqual(32, score.BankAtDeath);
            Assert.AreEqual(36, score.AlreadyBanked);
            Assert.AreEqual(68, score.RecapTotal);
            Assert.AreEqual(
                score.TimePoints + score.StagePoints + score.InstarPoints
                + score.DamageDealtPoints + score.DamageTakenPoints + score.EggPoints,
                score.BankAtDeath);
        }

        [Test]
        public void CapsAndMissingStagesDoNotInventPoints()
        {
            LifeScoreConfig config = LifeScoreConfig.CreateDefault();
            LifeRecord life = new LifeRecord();
            life.Species = SpeciesId.Dragonfly;
            life.HasStage = true;
            life.HighestStage = LifeStageId.Larva;
            life.HighestInstar = 100;
            life.SecondsAlive = 100000f;
            life.DamageDealt = 10000f;
            life.DamageTaken = 10000f;
            life.EggsLaid = 100;
            life.NpcKillEcoPoints = -4;

            LifeScoreBreakdown score = LifeScoreRules.Score(life, config);
            Assert.AreEqual(config.MaxTimePoints, score.TimePoints);
            Assert.AreEqual(0, score.StagePoints);
            Assert.AreEqual(0, score.InstarPoints);
            Assert.AreEqual(config.MaxDamageDealtPoints, score.DamageDealtPoints);
            Assert.AreEqual(config.MaxDamageTakenPoints, score.DamageTakenPoints);
            Assert.AreEqual(config.MaxCountedEggs * config.PointsPerEgg, score.EggPoints);
            Assert.AreEqual(0, score.NpcKillPoints);

            life.HasStage = false;
            life.HighestStage = LifeStageId.Adult;
            life.SecondsAlive = -5f;
            Assert.AreEqual(0, LifeScoreRules.Score(life, config).StagePoints);
            Assert.AreEqual(0, LifeScoreRules.Score(life, config).TimePoints);
            Assert.Throws<ArgumentNullException>(() => LifeScoreRules.Score(null, config));
        }

        [Test]
        public void TheAccumulatorKeepsTheFurthestStageAndSplitsPrey()
        {
            LifeStatsAccumulator life = new LifeStatsAccumulator();
            Assert.IsFalse(life.TryFinish(DeathCause.Starved, false, default, false, 0, out LifeRecord missing));
            Assert.IsNull(missing);

            life.Begin(1, 4, SpeciesId.Dragonfly, LifeStageId.Nymph, 4, true);
            life.NoteGrowth(LifeStageId.Adult, 0);
            life.NoteGrowth(LifeStageId.Nymph, 9);
            life.Tick(36f);
            life.Tick(float.NaN);
            life.AddEggs(4);
            life.AddEggs(-2);
            life.AddAssistEcoPoints(3);

            BugCombatant killer = PvpFixtures.Dragonfly(1, lineage: 4);
            ObserveKill(life, ref killer, PvpFixtures.Dragonfly(10, false));
            ObserveKill(life, ref killer, PvpFixtures.Moth(11, true));
            ObserveKill(life, ref killer, PvpFixtures.Dragonfly(12, true));
            life.ObserveOutgoing(
                new BugStrikeResult(StrikeOutcome.Eaten, 20f, 0f, 0.7f, true, true, new KillReward(true, 0.5f, 14, true)),
                PvpFixtures.Dragonfly(1));

            BugStrikeResult incoming = PvpFixtures.Strike(PvpFixtures.Mantis(20, true), PvpFixtures.Dragonfly(1, lineage: 9));
            life.ObserveIncoming(incoming);

            Assert.IsTrue(life.TryFinish(DeathCause.Eaten, true, SpeciesId.Moth, true, 8, out LifeRecord record));
            Assert.IsFalse(life.TryFinish(DeathCause.Starved, true, SpeciesId.Dragonfly, false, 1, out LifeRecord again));
            Assert.AreEqual(DeathCause.Eaten, again.Cause);
            Assert.AreEqual(SpeciesId.Moth, again.KillerSpecies);
            Assert.IsTrue(again.HasKiller);
            Assert.IsTrue(again.KillerWasPlayer);
            Assert.AreEqual(8, again.KillerLineageId);

            Assert.AreEqual(LifeStageId.Adult, record.HighestStage);
            Assert.AreEqual(0, record.HighestInstar);
            Assert.AreEqual(36f, record.SecondsAlive, 0.001f);
            Assert.AreEqual(4, record.EggsLaid);
            Assert.AreEqual(1, record.NpcPreyEaten);
            Assert.AreEqual(1, record.PlayerPreyEaten);
            Assert.AreEqual(1, record.PvpKills);
            Assert.AreEqual(PvpCombatConfig.DefaultNpcKillEcoPoints, record.NpcKillEcoPoints);
            Assert.AreEqual(PvpCombatConfig.DefaultPlayerKillEcoPoints, record.PlayerKillEcoPoints);
            Assert.AreEqual(PvpCombatConfig.DefaultPlayerKillEcoPoints, record.PvpKillEcoPoints);
            Assert.AreEqual(3, record.AssistEcoPoints);
            Assert.Greater(record.DamageDealt, 0f);
            Assert.Greater(record.DamageTaken, 0f);

            life.AddEggs(10);
            Assert.AreEqual(4, life.ToRecord().EggsLaid);

            LifeScoreBreakdown score = LifeScoreRules.Score(record, PvpFixtures.Scores);
            Assert.AreEqual(
                record.NpcKillEcoPoints + record.PlayerKillEcoPoints + record.PvpKillEcoPoints + record.AssistEcoPoints,
                score.AlreadyBanked);
            Assert.Greater(score.BankAtDeath, 0);
            Assert.AreEqual(score.AlreadyBanked + score.BankAtDeath, score.RecapTotal);

            LifeStatsAccumulator starved = new LifeStatsAccumulator();
            starved.Begin(2, 0, SpeciesId.Moth, LifeStageId.Adult, 0, true);
            Assert.IsTrue(starved.TryFinish(DeathCause.Starved, false, SpeciesId.Dragonfly, false, 0, out LifeRecord hunger));
            Assert.IsFalse(hunger.HasKiller);
            Assert.AreEqual(DeathCause.Starved, hunger.Cause);

            LifeStatsAccumulator unknown = new LifeStatsAccumulator();
            unknown.Begin(3, 0, SpeciesId.Dragonfly, LifeStageId.Adult, 0, true);
            Assert.IsTrue(unknown.TryFinish(DeathCause.Eaten, true, (SpeciesId)99, true, 3, out LifeRecord badKiller));
            Assert.IsFalse(badKiller.HasKiller);
        }

        [Test]
        public void LifeRecordIsPlainSerializableData()
        {
            object[] attributes = typeof(LifeRecord).GetCustomAttributes(typeof(SerializableAttribute), false);
            Assert.AreEqual(1, attributes.Length);
            Assert.AreEqual(0, typeof(LifeRecord).GetProperties().Length);

            FieldInfo[] fields = typeof(LifeRecord).GetFields(BindingFlags.Instance | BindingFlags.Public);
            Assert.Greater(fields.Length, 0);
            Assert.AreEqual(0, typeof(LifeRecord).GetFields(BindingFlags.Instance | BindingFlags.NonPublic).Length);
            for (int i = 0; i < fields.Length; i++)
            {
                Type type = fields[i].FieldType;
                Assert.IsTrue(type.IsPrimitive || type.IsEnum, fields[i].Name);
            }
        }

        private static void ObserveKill(LifeStatsAccumulator life, ref BugCombatant killer, BugCombatant victim)
        {
            PvpCombatConfig config = PvpFixtures.Config;
            for (int i = 0; i < 8 && victim.IsAlive && victim.Vitality > 0f; i++)
            {
                BugStrikeResult result = PvpStrikeRules.Resolve(killer, victim, 1f, 1f, config);
                life.ObserveOutgoing(result, victim);
                victim = victim.ApplyDefender(result);
                killer = killer.ApplyAttacker(result);
                killer = killer.Tick(killer.StrikeCooldownRemaining, config);
                if (result.Eaten) return;
            }

            Assert.Fail("Expected the life to record a kill.");
        }
    }
}
