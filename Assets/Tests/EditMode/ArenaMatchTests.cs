using System;
using System.Collections.Generic;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class ArenaMatchTests
    {
        private const ulong Host = 0;
        private const ulong Guest = 1;
        private const ulong Third = 2;

        [Test]
        public void FirstToTheKillTargetEndsTheMatch()
        {
            ArenaMatch match = Started(killTarget: 2, timeLimit: 60f, respawn: 0f, protection: 0f);
            var order = new List<string>();
            match.FatalityRecorded += _ => order.Add("kill");
            match.MatchEnded += _ => order.Add("end");

            ArenaStrikeAuthorization open = match.TryAuthorizeStrike(Guest, Host);
            Assert.IsTrue(open.Allowed);
            Assert.AreEqual(ArenaDeny.None, open.Deny);

            ArenaKillResult first = match.TryRecordKill(Host, Guest);
            Assert.IsTrue(first.Applied);
            Assert.IsTrue(first.KillCredited);
            Assert.AreEqual(ArenaDeathKind.Kill, first.Kind);
            Assert.AreEqual(1, first.AttackerKills);
            Assert.AreEqual(1, first.VictimDeaths);
            Assert.IsFalse(first.EndedMatch);
            Assert.AreEqual(ArenaPhase.InProgress, match.Phase);
            Assert.IsTrue(match.TryRespawn(Guest).Respawned);

            ArenaKillResult winning = match.TryRecordKill(Host, Guest);
            Assert.IsTrue(winning.EndedMatch);
            Assert.AreEqual(2, winning.AttackerKills);
            Assert.AreEqual(ArenaPhase.Ended, match.Phase);
            Assert.IsTrue(match.TryGetOutcome(out ArenaMatchOutcome outcome));
            Assert.IsTrue(outcome.HasWinner);
            Assert.IsFalse(outcome.IsDraw);
            Assert.IsTrue(outcome.WonByKillTarget);
            Assert.AreEqual(Host, outcome.WinnerId);
            Assert.Less(outcome.ElapsedSeconds, match.TimeLimitSeconds);
            CollectionAssert.AreEqual(new[] { "kill", "kill", "end" }, order);

            ArenaKillResult late = match.TryRecordKill(Guest, Host);
            Assert.IsFalse(late.Applied);
            Assert.AreEqual(ArenaDeny.MatchNotRunning, late.Deny);
            Assert.IsTrue(match.TryGetPlayer(Host, out ArenaStanding host));
            Assert.AreEqual(2, host.Kills);
            Assert.AreEqual(0, host.Deaths);
            Assert.AreEqual(SpeciesId.Dragonfly, host.Species);
            Assert.IsTrue(match.TryGetPlayer(Guest, out ArenaStanding guest));
            Assert.AreEqual(SpeciesId.Moth, guest.Species);
            Assert.AreEqual(2, guest.Deaths);
            Assert.AreEqual(0, guest.Kills);

            match.Tick(match.TimeLimitSeconds);
            Assert.IsTrue(match.TryGetOutcome(out ArenaMatchOutcome still));
            Assert.IsTrue(still.WonByKillTarget);
            Assert.AreEqual(Host, still.WinnerId);
            Assert.AreEqual(outcome.ElapsedSeconds, still.ElapsedSeconds);
        }

        [Test]
        public void TimeLimitGivesTheMatchToTheHigherKillCount()
        {
            ArenaMatch match = Started(killTarget: 10, timeLimit: 20f, respawn: 0f, protection: 0f);
            Assert.IsTrue(match.TryRecordKill(Host, Guest).Applied);
            Assert.IsTrue(match.TryRespawn(Guest).Respawned);
            Assert.IsTrue(match.TryRecordKill(Host, Guest).Applied);

            match.Tick(19f);
            Assert.AreEqual(ArenaPhase.InProgress, match.Phase);
            Assert.IsFalse(match.TryGetOutcome(out _));

            bool ended = false;
            match.MatchEnded += result =>
            {
                ended = true;
                Assert.IsTrue(result.HasWinner);
                Assert.AreEqual(Host, result.WinnerId);
                Assert.IsFalse(result.WonByKillTarget);
                Assert.IsFalse(result.IsDraw);
            };
            match.Tick(1f);

            Assert.IsTrue(ended);
            Assert.AreEqual(ArenaPhase.Ended, match.Phase);
            Assert.IsTrue(match.TryGetOutcome(out ArenaMatchOutcome outcome));
            Assert.AreEqual(Host, outcome.WinnerId);
            Assert.GreaterOrEqual(outcome.ElapsedSeconds, 20f);

            var board = new List<ArenaStanding>();
            match.CopyStandings(board);
            Assert.AreEqual(2, board.Count);
            Assert.AreEqual(Host, board[0].PlayerId);
            Assert.AreEqual(2, board[0].Kills);
            Assert.AreEqual(Guest, board[1].PlayerId);
            Assert.AreEqual(0, board[1].Kills);
            Assert.AreEqual(2, board[1].Deaths);
        }

        [Test]
        public void FewerDeathsBreaksAKillTie()
        {
            // A straight trade leaves both on one death. The third body gives the host a kill
            // without wiping the death the guest then scores, so the kill counts match and the deaths do not.
            ArenaMatch match = Started(killTarget: 10, timeLimit: 30f, respawn: 0f, protection: 0f);
            Assert.IsTrue(match.TryJoin(Third, SpeciesId.PrayingMantis));
            Assert.IsTrue(match.TryRecordKill(Host, Third).KillCredited);
            ArenaKillResult answer = match.TryRecordKill(Guest, Host);
            Assert.IsTrue(answer.KillCredited);
            Assert.AreEqual(Guest, answer.AttackerId);
            Assert.AreEqual(1, answer.AttackerKills);

            var board = new List<ArenaStanding>();
            match.CopyStandings(board);
            Assert.AreEqual(3, board.Count);
            Assert.AreEqual(Guest, board[0].PlayerId);
            Assert.AreEqual(1, board[0].Kills);
            Assert.AreEqual(0, board[0].Deaths);
            Assert.AreEqual(Host, board[1].PlayerId);
            Assert.AreEqual(1, board[1].Kills);
            Assert.AreEqual(1, board[1].Deaths);
            Assert.AreEqual(Third, board[2].PlayerId);
            Assert.AreEqual(0, board[2].Kills);

            match.Tick(30f);
            Assert.IsTrue(match.TryGetOutcome(out ArenaMatchOutcome outcome));
            Assert.IsTrue(outcome.HasWinner);
            Assert.IsFalse(outcome.IsDraw);
            Assert.IsFalse(outcome.WonByKillTarget);
            Assert.AreEqual(Guest, outcome.WinnerId);
        }

        [Test]
        public void EqualKillsAndDeathsDrawAtTheHorn()
        {
            ArenaMatch match = Started(killTarget: 10, timeLimit: 15f, respawn: 0f, protection: 0f);
            Assert.IsTrue(match.TryJoin(Third, SpeciesId.PrayingMantis));
            Assert.IsTrue(match.TryRecordKill(Host, Guest).Applied);
            Assert.IsTrue(match.TryRespawn(Guest).Respawned);
            Assert.IsTrue(match.TryRecordKill(Guest, Host).Applied);

            match.Tick(15f);
            Assert.IsTrue(match.TryGetOutcome(out ArenaMatchOutcome outcome));
            Assert.IsFalse(outcome.HasWinner);
            Assert.IsTrue(outcome.IsDraw);
            Assert.IsFalse(outcome.WonByKillTarget);

            var board = new List<ArenaStanding>();
            match.CopyStandings(board);
            Assert.AreEqual(3, board.Count);
            Assert.AreEqual(Host, board[0].PlayerId);
            Assert.AreEqual(1, board[0].Kills);
            Assert.AreEqual(1, board[0].Deaths);
            Assert.AreEqual(Guest, board[1].PlayerId);
            Assert.AreEqual(1, board[1].Kills);
            Assert.AreEqual(1, board[1].Deaths);
            Assert.AreEqual(Third, board[2].PlayerId);
            Assert.AreEqual(0, board[2].Kills);
            Assert.AreEqual(0, board[2].Deaths);
        }

        [Test]
        public void SpawnProtectionRejectsDamageAndKills()
        {
            ArenaMatch match = Started(killTarget: 5, timeLimit: 100f, respawn: 0f, protection: 2f);
            Assert.IsTrue(match.IsSpawnProtected(Host));
            Assert.IsTrue(match.IsSpawnProtected(Guest));
            Assert.AreEqual(2f, Standing(match, Host).SpawnProtectionRemaining, 0.0001f);

            int recorded = 0;
            match.FatalityRecorded += _ => recorded++;

            ArenaStrikeAuthorization fromHost = match.TryAuthorizeStrike(Host, Guest);
            Assert.IsFalse(fromHost.Allowed);
            Assert.AreEqual(ArenaDeny.Participation, fromHost.Deny);
            Assert.AreEqual(StrikeOutcome.AttackerProtected, fromHost.Block);

            ArenaStrikeAuthorization fromGuest = match.TryAuthorizeStrike(Guest, Host);
            Assert.AreEqual(StrikeOutcome.AttackerProtected, fromGuest.Block);

            ArenaKillResult blocked = match.TryRecordKill(Host, Guest);
            Assert.IsFalse(blocked.Applied);
            Assert.AreEqual(StrikeOutcome.AttackerProtected, blocked.Block);
            Assert.AreEqual(0, recorded);
            Assert.AreEqual(0, Standing(match, Host).Kills);
            Assert.AreEqual(0, Standing(match, Guest).Deaths);

            match.Tick(2f);
            Assert.IsFalse(match.IsSpawnProtected(Host));
            Assert.IsFalse(match.IsSpawnProtected(Guest));
            Assert.IsTrue(match.TryAuthorizeStrike(Host, Guest).Allowed);

            Assert.IsTrue(match.TryRecordKill(Host, Guest).KillCredited);
            Assert.AreEqual(1, recorded);
            Assert.IsTrue(match.TryRespawn(Guest).Respawned);
            Assert.IsTrue(match.IsSpawnProtected(Guest));
            Assert.IsFalse(match.IsSpawnProtected(Host));

            ArenaStrikeAuthorization ontoShield = match.TryAuthorizeStrike(Host, Guest);
            Assert.AreEqual(StrikeOutcome.DefenderProtected, ontoShield.Block);
            ArenaKillResult ontoShieldKill = match.TryRecordKill(Host, Guest);
            Assert.IsFalse(ontoShieldKill.Applied);
            Assert.AreEqual(StrikeOutcome.DefenderProtected, ontoShieldKill.Block);

            ArenaKillResult fromShield = match.TryRecordKill(Guest, Host);
            Assert.AreEqual(StrikeOutcome.AttackerProtected, fromShield.Block);
            Assert.AreEqual(1, Standing(match, Host).Kills);
            Assert.AreEqual(1, Standing(match, Guest).Deaths);

            match.Tick(2f);
            Assert.IsTrue(match.TryRecordKill(Host, Guest).Applied);
            Assert.IsFalse(Standing(match, Guest).IsAlive);
            ArenaKillResult corpse = match.TryRecordKill(Guest, Host);
            Assert.AreEqual(StrikeOutcome.AttackerDead, corpse.Block);
            ArenaKillResult onCorpse = match.TryRecordKill(Host, Guest);
            Assert.AreEqual(StrikeOutcome.DefenderDead, onCorpse.Block);
            Assert.AreEqual(2, Standing(match, Host).Kills);
        }

        [Test]
        public void RespawnOpensWhenTheDelayElapses()
        {
            ArenaMatch match = Started(killTarget: 10, timeLimit: 120f, respawn: 3f, protection: 2f);
            match.Tick(2f);
            Assert.IsTrue(match.TryRecordKill(Host, Guest).Applied);
            Assert.AreEqual(3f, match.TimeUntilRespawn(Guest), 0.0001f);
            Assert.IsFalse(Standing(match, Guest).IsAlive);
            Assert.AreEqual(0f, match.TimeUntilRespawn(Host), 0.0001f);

            ArenaRespawnResult early = match.TryRespawn(Guest);
            Assert.IsFalse(early.Respawned);
            Assert.AreEqual(ArenaDeny.RespawnPending, early.Deny);
            Assert.AreEqual(StrikeOutcome.AttackerDead, match.TryRecordKill(Guest, Host).Block);

            int respawns = 0;
            match.Respawned += result =>
            {
                respawns++;
                Assert.IsTrue(result.Respawned);
                Assert.AreEqual(Guest, result.PlayerId);
                Assert.AreEqual(2f, result.SpawnProtectionSeconds, 0.0001f);
            };

            match.Tick(2.5f);
            Assert.AreEqual(0.5f, match.TimeUntilRespawn(Guest), 0.0001f);
            Assert.AreEqual(ArenaDeny.RespawnPending, match.TryRespawn(Guest).Deny);

            match.Tick(0.5f);
            Assert.AreEqual(0f, match.TimeUntilRespawn(Guest), 0.0001f);
            Assert.IsFalse(Standing(match, Guest).IsAlive);
            ArenaRespawnResult ready = match.TryRespawn(Guest);
            Assert.IsTrue(ready.Respawned);
            Assert.AreEqual(1, respawns);
            Assert.IsTrue(match.IsSpawnProtected(Guest));
            Assert.AreEqual(2f, Standing(match, Guest).SpawnProtectionRemaining, 0.0001f);
            Assert.AreEqual(ArenaDeny.StillAlive, match.TryRespawn(Guest).Deny);

            match.Tick(2f);
            Assert.IsFalse(match.IsSpawnProtected(Guest));
            Assert.IsTrue(match.TryAuthorizeStrike(Guest, Host).Allowed);
            Assert.IsTrue(match.TryRecordKill(Guest, Host).KillCredited);
        }

        [Test]
        public void APlayerWhoLeavesIsOffTheBoard()
        {
            ArenaMatch match = Started(killTarget: 10, timeLimit: 90f, respawn: 3f, protection: 0f);
            Assert.IsTrue(match.TryJoin(Third, SpeciesId.PrayingMantis));
            Assert.IsTrue(match.TryRecordKill(Host, Guest).Applied);
            Assert.AreEqual(3f, match.TimeUntilRespawn(Guest), 0.0001f);

            Assert.IsTrue(match.TryLeave(Third));
            Assert.IsFalse(match.TryLeave(Third));
            Assert.AreEqual(2, match.PlayerCount);
            Assert.IsFalse(match.TryGetPlayer(Third, out _));
            Assert.AreEqual(ArenaDeny.UnknownPlayer, match.TryRecordKill(Third, Host).Deny);
            Assert.AreEqual(ArenaDeny.UnknownPlayer, match.TryAuthorizeStrike(Host, Third).Deny);
            Assert.AreEqual(ArenaPhase.InProgress, match.Phase);

            Assert.AreEqual(1, Standing(match, Host).Kills);
            Assert.AreEqual(1, Standing(match, Guest).Deaths);
            Assert.AreEqual(SpeciesId.Dragonfly, Standing(match, Host).Species);

            Assert.IsTrue(match.TryLeave(Guest));
            Assert.AreEqual(0f, match.TimeUntilRespawn(Guest), 0.0001f);
            Assert.IsTrue(match.TryRecordKill(Host, Host).Applied);
            Assert.AreEqual(1, Standing(match, Host).Kills);
            Assert.AreEqual(1, Standing(match, Host).Deaths);
            Assert.AreEqual(ArenaPhase.InProgress, match.Phase);

            var board = new List<ArenaStanding>();
            match.CopyStandings(board);
            Assert.AreEqual(1, board.Count);
            Assert.AreEqual(Host, board[0].PlayerId);
        }

        [Test]
        public void RematchClearsScoresAndReturnsToWaiting()
        {
            ArenaMatch match = Started(killTarget: 1, timeLimit: 40f, respawn: 3f, protection: 1f);
            match.Tick(1f);
            ArenaKillResult win = match.TryRecordKill(Host, Guest);
            Assert.IsTrue(win.EndedMatch);
            Assert.IsFalse(Standing(match, Guest).IsAlive);
            Assert.AreEqual(1, Standing(match, Host).Kills);

            match.Rematch();
            Assert.AreEqual(ArenaPhase.Waiting, match.Phase);
            Assert.AreEqual(0f, match.ElapsedSeconds, 0.0001f);
            Assert.IsFalse(match.TryGetOutcome(out _));
            Assert.AreEqual(2, match.PlayerCount);
            Assert.AreEqual(0, Standing(match, Host).Kills);
            Assert.AreEqual(0, Standing(match, Host).Deaths);
            Assert.IsTrue(Standing(match, Host).IsAlive);
            Assert.AreEqual(0f, Standing(match, Host).SpawnProtectionRemaining, 0.0001f);
            Assert.AreEqual(SpeciesId.Dragonfly, Standing(match, Host).Species);
            Assert.AreEqual(0, Standing(match, Guest).Deaths);
            Assert.IsTrue(Standing(match, Guest).IsAlive);
            Assert.AreEqual(SpeciesId.Moth, Standing(match, Guest).Species);
            Assert.IsTrue(match.TrySetSpecies(Guest, SpeciesId.PrayingMantis));

            Assert.IsTrue(match.TryStart());
            Assert.AreEqual(ArenaPhase.InProgress, match.Phase);
            Assert.AreEqual(SpeciesId.PrayingMantis, Standing(match, Guest).Species);
            match.Tick(1f);
            ArenaKillResult again = match.TryRecordKill(Guest, Host);
            Assert.IsTrue(again.EndedMatch);
            Assert.AreEqual(1, again.AttackerKills);
            Assert.IsTrue(match.TryGetOutcome(out ArenaMatchOutcome outcome));
            Assert.AreEqual(Guest, outcome.WinnerId);
            Assert.IsTrue(outcome.WonByKillTarget);
            Assert.AreEqual(0, Standing(match, Host).Kills);
        }

        [Test]
        public void SelfAndEnvironmentDeathsScoreNoKill()
        {
            ArenaMatch match = Started(killTarget: 3, timeLimit: 80f, respawn: 3f, protection: 2f);
            ArenaKillResult suicide = match.TryRecordKill(Host, Host);
            Assert.IsTrue(suicide.Applied);
            Assert.IsFalse(suicide.KillCredited);
            Assert.AreEqual(ArenaDeathKind.Self, suicide.Kind);
            Assert.AreEqual(1, suicide.VictimDeaths);
            Assert.AreEqual(0, Standing(match, Host).Kills);
            Assert.AreEqual(1, Standing(match, Host).Deaths);
            Assert.IsFalse(Standing(match, Host).IsAlive);
            Assert.AreEqual(StrikeOutcome.DefenderDead, match.TryRecordKill(Host, Host).Block);

            Assert.IsTrue(match.IsSpawnProtected(Guest));
            ArenaKillResult hazard = match.TryRecordEnvironmentDeath(Guest);
            Assert.IsTrue(hazard.Applied);
            Assert.AreEqual(ArenaDeathKind.Environment, hazard.Kind);
            Assert.IsFalse(hazard.KillCredited);
            Assert.AreEqual(1, hazard.VictimDeaths);
            Assert.AreEqual(0, Standing(match, Guest).Kills);
            Assert.AreEqual(0, Standing(match, Host).Kills);
            Assert.AreEqual(StrikeOutcome.DefenderDead, match.TryRecordEnvironmentDeath(Guest).Block);
            Assert.AreEqual(ArenaPhase.InProgress, match.Phase);
            Assert.IsFalse(match.TryGetOutcome(out _));

            ArenaStrikeAuthorization selfHit = match.TryAuthorizeStrike(Guest, Guest);
            Assert.IsFalse(selfHit.Allowed);
            Assert.AreEqual(StrikeOutcome.Self, selfHit.Block);
        }

        [Test]
        public void SettingsRejectNonsenseAndTheRosterStaysInTheLobby()
        {
            ArenaSettings defaults = new ArenaSettings();
            Assert.AreEqual(ArenaSettings.DefaultKillTarget, defaults.KillTarget);
            Assert.AreEqual(ArenaSettings.DefaultTimeLimitSeconds, defaults.TimeLimitSeconds);
            Assert.AreEqual(ArenaSettings.DefaultRespawnDelaySeconds, defaults.RespawnDelaySeconds);
            Assert.AreEqual(ArenaSettings.DefaultSpawnProtectionSeconds, defaults.SpawnProtectionSeconds);
            Assert.AreEqual(10, defaults.KillTarget);
            Assert.AreEqual(300f, defaults.TimeLimitSeconds);
            Assert.AreEqual(3f, defaults.RespawnDelaySeconds);
            Assert.AreEqual(2f, defaults.SpawnProtectionSeconds);

            Assert.Throws<ArgumentOutOfRangeException>(() => new ArenaSettings(0, 10f, 0f, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ArenaSettings(1, 0f, 0f, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ArenaSettings(1, float.NaN, 0f, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ArenaSettings(1, 10f, -1f, 0f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new ArenaSettings(1, 10f, 0f, float.PositiveInfinity));
            Assert.Throws<ArgumentNullException>(() => new ArenaMatch(null));

            ArenaMatch match = new ArenaMatch(new ArenaSettings());
            Assert.IsFalse(match.TryJoin(Host, (SpeciesId)99));
            Assert.IsFalse(match.TryStart());
            Assert.IsTrue(match.TryJoin(Host, SpeciesId.Dragonfly));
            Assert.IsFalse(match.TryJoin(Host, SpeciesId.Moth));
            Assert.IsFalse(match.TryStart());
            Assert.IsTrue(match.TrySetSpecies(Host, SpeciesId.Moth));
            Assert.IsTrue(match.TryJoin(Guest, SpeciesId.Dragonfly));
            Assert.IsTrue(match.TryStart());
            Assert.IsFalse(match.TrySetSpecies(Host, SpeciesId.Dragonfly));
            Assert.IsFalse(match.TryStart());
            Assert.AreEqual(SpeciesId.Moth, Standing(match, Host).Species);

            float elapsed = match.ElapsedSeconds;
            match.Tick(float.NaN);
            match.Tick(-1f);
            Assert.AreEqual(elapsed, match.ElapsedSeconds);
            Assert.IsTrue(match.IsSpawnProtected(Host));

            Assert.IsTrue(match.TryJoin(Third, SpeciesId.PrayingMantis));
            Assert.IsTrue(match.IsSpawnProtected(Third));
            Assert.AreEqual(0, Standing(match, Third).Kills);
        }

        private static ArenaMatch Started(int killTarget, float timeLimit, float respawn, float protection)
        {
            ArenaMatch match = new ArenaMatch(new ArenaSettings(killTarget, timeLimit, respawn, protection));
            Assert.IsTrue(match.TryJoin(Host, SpeciesId.Dragonfly));
            Assert.IsTrue(match.TryJoin(Guest, SpeciesId.Moth));
            Assert.AreEqual(ArenaPhase.Waiting, match.Phase);
            Assert.IsTrue(match.TryStart());
            Assert.AreEqual(ArenaPhase.InProgress, match.Phase);
            return match;
        }

        private static ArenaStanding Standing(ArenaMatch match, ulong playerId)
        {
            Assert.IsTrue(match.TryGetPlayer(playerId, out ArenaStanding standing));
            return standing;
        }
    }
}
