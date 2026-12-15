using System;
using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// One PvP arena match. The host owns the instance: there is no static match.
    /// Player ids are network client ids (<see cref="ulong"/>, and 0 is legal). Species is <see cref="SpeciesId"/>.
    /// Advance the clock with <see cref="Tick"/> after resolving this frame's strikes, passing seconds elapsed.
    /// Call <see cref="TryAuthorizeStrike"/> before applying damage, <see cref="TryRecordKill"/> when a bite kills,
    /// and <see cref="TryRecordEnvironmentDeath"/> for a hazard. Hitting yourself is not damage: record it with
    /// <see cref="TryRecordKill"/> of the same id (a death, no kill credit).
    /// A shielded or dead player is rejected by <see cref="PvpStrikeRules.TryGetParticipationBlock"/>, the same gate
    /// as a marsh bite, so arena scoring cannot disagree with combat about spawn protection.
    /// Food chain, range, and damage stay in <see cref="PvpStrikeRules.Resolve"/>. Any joined species may score;
    /// the host decides the bite landed, then reports the kill.
    /// Return values are what the host replicates. The events fire with that same result for host-local UI.
    /// </summary>
    public sealed class ArenaMatch
    {
        public const int MinPlayers = 2;

        private readonly int killTarget;
        private readonly float timeLimitSeconds;
        private readonly float respawnDelaySeconds;
        private readonly float spawnProtectionSeconds;
        private readonly List<Player> players;

        private float elapsed;
        private ArenaMatchOutcome outcome;
        private bool hasOutcome;
        private bool endPending;

        public ArenaMatch(ArenaSettings settings)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            settings.Validate();
            killTarget = settings.KillTarget;
            timeLimitSeconds = settings.TimeLimitSeconds;
            respawnDelaySeconds = settings.RespawnDelaySeconds;
            spawnProtectionSeconds = settings.SpawnProtectionSeconds;
            players = new List<Player>(8);
        }

        public ArenaPhase Phase { get; private set; } = ArenaPhase.Waiting;
        public float ElapsedSeconds => elapsed;
        public int PlayerCount => players.Count;
        public int KillTarget => killTarget;
        public float TimeLimitSeconds => timeLimitSeconds;
        public float RespawnDelaySeconds => respawnDelaySeconds;
        public float SpawnProtectionSeconds => spawnProtectionSeconds;

        /// <summary>A death was scored (kill, self, or environment). Rejections do not raise this.</summary>
        public event Action<ArenaKillResult> FatalityRecorded;

        /// <summary>A player finished respawning and has a fresh shield.</summary>
        public event Action<ArenaRespawnResult> Respawned;

        /// <summary>The match just ended. <see cref="TryGetOutcome"/> returns the same value.</summary>
        public event Action<ArenaMatchOutcome> MatchEnded;

        public bool TryJoin(ulong playerId, SpeciesId species)
        {
            if (Phase == ArenaPhase.Ended) return false;
            if (SpeciesCatalog.Get(species) == null) return false;
            if (Find(playerId) != null) return false;

            Player player = new Player(playerId, species);
            if (Phase == ArenaPhase.InProgress)
                player.SpawnProtectionRemaining = spawnProtectionSeconds;
            players.Add(player);
            return true;
        }

        public bool TryLeave(ulong playerId)
        {
            for (int i = 0; i < players.Count; i++)
            {
                if (players[i].Id != playerId) continue;
                players.RemoveAt(i);
                return true;
            }

            return false;
        }

        /// <summary>Species is locked when the match starts, so a kill stays with the bug they spawned.</summary>
        public bool TrySetSpecies(ulong playerId, SpeciesId species)
        {
            if (Phase != ArenaPhase.Waiting) return false;
            if (SpeciesCatalog.Get(species) == null) return false;
            Player player = Find(playerId);
            if (player == null) return false;
            player.Species = species;
            return true;
        }

        public bool TryStart()
        {
            if (Phase != ArenaPhase.Waiting) return false;
            if (players.Count < MinPlayers) return false;

            Phase = ArenaPhase.InProgress;
            elapsed = 0f;
            hasOutcome = false;
            endPending = false;
            for (int i = 0; i < players.Count; i++)
            {
                Player player = players[i];
                player.Kills = 0;
                player.Deaths = 0;
                player.IsAlive = true;
                player.TimeUntilRespawn = 0f;
                player.SpawnProtectionRemaining = spawnProtectionSeconds;
            }

            return true;
        }

        /// <summary>
        /// Moves the clock, shields, and respawn timers. A non-finite or negative delta does nothing,
        /// matching <see cref="BugCombatant.Tick"/>, so a bad frame cannot open a shielded target.
        /// No effect unless the match is in progress. Crossing the time limit ends the match.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (Phase != ArenaPhase.InProgress) return;
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime <= 0f) return;

            elapsed += deltaTime;
            for (int i = 0; i < players.Count; i++)
                Advance(players[i], deltaTime);

            ResolveClock();
            RaiseEnd();
        }

        public ArenaStrikeAuthorization TryAuthorizeStrike(ulong attackerId, ulong victimId)
        {
            if (Phase != ArenaPhase.InProgress)
                return new ArenaStrikeAuthorization(false, ArenaDeny.MatchNotRunning, StrikeOutcome.Invalid);

            Player attacker = Find(attackerId);
            Player victim = Find(victimId);
            if (attacker == null || victim == null)
                return new ArenaStrikeAuthorization(false, ArenaDeny.UnknownPlayer, StrikeOutcome.Invalid);

            int victimGate = attackerId == victimId ? 1 : 2;
            if (PvpStrikeRules.TryGetParticipationBlock(GateBody(1, attacker), GateBody(victimGate, victim), out StrikeOutcome block))
                return new ArenaStrikeAuthorization(false, ArenaDeny.Participation, block);

            return new ArenaStrikeAuthorization(true, ArenaDeny.None, StrikeOutcome.Invalid);
        }

        /// <summary>
        /// Scores a player kill. The same id on both sides is a self-kill: one death, no kill credit,
        /// including while spawn protection is up. A shielded or dead attacker, or a shielded or dead victim, changes nothing.
        /// </summary>
        public ArenaKillResult TryRecordKill(ulong attackerId, ulong victimId)
        {
            if (Phase != ArenaPhase.InProgress)
                return RejectKill(attackerId, victimId, ArenaDeny.MatchNotRunning, StrikeOutcome.Invalid);

            Player attacker = Find(attackerId);
            if (attacker == null)
                return RejectKill(attackerId, victimId, ArenaDeny.UnknownPlayer, StrikeOutcome.Invalid);

            if (attackerId == victimId)
            {
                if (!attacker.IsAlive)
                    return RejectKill(attackerId, victimId, ArenaDeny.Participation, StrikeOutcome.DefenderDead);
                return ApplyDeath(attacker, null, ArenaDeathKind.Self);
            }

            Player victim = Find(victimId);
            if (victim == null)
                return RejectKill(attackerId, victimId, ArenaDeny.UnknownPlayer, StrikeOutcome.Invalid);

            if (PvpStrikeRules.TryGetParticipationBlock(GateBody(1, attacker), GateBody(2, victim), out StrikeOutcome block))
                return RejectKill(attackerId, victimId, ArenaDeny.Participation, block);

            return ApplyDeath(victim, attacker, ArenaDeathKind.Kill);
        }

        /// <summary>
        /// A hazard or the world. One death, no kill. Spawn protection does not stop it.
        /// An already dead player is rejected, so a body cannot be scored twice.
        /// </summary>
        public ArenaKillResult TryRecordEnvironmentDeath(ulong victimId)
        {
            if (Phase != ArenaPhase.InProgress)
                return RejectKill(0, victimId, ArenaDeny.MatchNotRunning, StrikeOutcome.Invalid);

            Player victim = Find(victimId);
            if (victim == null)
                return RejectKill(0, victimId, ArenaDeny.UnknownPlayer, StrikeOutcome.Invalid);
            if (!victim.IsAlive)
                return RejectKill(0, victimId, ArenaDeny.Participation, StrikeOutcome.DefenderDead);

            return ApplyDeath(victim, null, ArenaDeathKind.Environment);
        }

        public ArenaRespawnResult TryRespawn(ulong playerId)
        {
            if (Phase != ArenaPhase.InProgress)
                return new ArenaRespawnResult(false, playerId, 0f, ArenaDeny.MatchNotRunning);

            Player player = Find(playerId);
            if (player == null)
                return new ArenaRespawnResult(false, playerId, 0f, ArenaDeny.UnknownPlayer);
            if (player.IsAlive)
                return new ArenaRespawnResult(false, playerId, 0f, ArenaDeny.StillAlive);
            if (player.TimeUntilRespawn > 0f)
                return new ArenaRespawnResult(false, playerId, 0f, ArenaDeny.RespawnPending);

            player.IsAlive = true;
            player.TimeUntilRespawn = 0f;
            player.SpawnProtectionRemaining = spawnProtectionSeconds;
            ArenaRespawnResult result = new ArenaRespawnResult(true, playerId, spawnProtectionSeconds, ArenaDeny.None);
            Respawned?.Invoke(result);
            return result;
        }

        /// <summary>Back to the lobby. Roster and species stay; scores, clock, shields, and the last outcome do not.</summary>
        public void Rematch()
        {
            Phase = ArenaPhase.Waiting;
            elapsed = 0f;
            hasOutcome = false;
            endPending = false;
            outcome = default;
            for (int i = 0; i < players.Count; i++)
            {
                Player player = players[i];
                player.Kills = 0;
                player.Deaths = 0;
                player.IsAlive = true;
                player.SpawnProtectionRemaining = 0f;
                player.TimeUntilRespawn = 0f;
            }
        }

        public bool TryGetOutcome(out ArenaMatchOutcome matchOutcome)
        {
            matchOutcome = outcome;
            return hasOutcome;
        }

        public bool TryGetPlayer(ulong playerId, out ArenaStanding standing)
        {
            Player player = Find(playerId);
            if (player == null)
            {
                standing = default;
                return false;
            }

            standing = ToStanding(player);
            return true;
        }

        /// <summary>Seconds until this corpse may respawn. Zero when they are alive, already ready, or not in the match.</summary>
        public float TimeUntilRespawn(ulong playerId)
        {
            Player player = Find(playerId);
            if (player == null || player.IsAlive) return 0f;
            return player.TimeUntilRespawn;
        }

        public bool IsSpawnProtected(ulong playerId)
        {
            Player player = Find(playerId);
            return player != null && player.IsAlive && player.SpawnProtectionRemaining > 0f;
        }

        /// <summary>
        /// Fills <paramref name="into"/> with every joined player, best first: more kills, then fewer deaths, then client id.
        /// The id key only stabilizes the board. It does not break a win-condition tie; that stays a draw.
        /// Reuse the list. The sort itself does not allocate.
        /// </summary>
        public void CopyStandings(List<ArenaStanding> into)
        {
            if (into == null) throw new ArgumentNullException(nameof(into));
            into.Clear();
            for (int i = 0; i < players.Count; i++)
                into.Add(ToStanding(players[i]));

            for (int i = 1; i < into.Count; i++)
            {
                ArenaStanding current = into[i];
                int j = i - 1;
                while (j >= 0 && CompareStandings(into[j], current) > 0)
                {
                    into[j + 1] = into[j];
                    j--;
                }

                into[j + 1] = current;
            }
        }

        private ArenaKillResult ApplyDeath(Player victim, Player killer, ArenaDeathKind kind)
        {
            victim.IsAlive = false;
            victim.SpawnProtectionRemaining = 0f;
            victim.TimeUntilRespawn = respawnDelaySeconds;
            if (victim.Deaths < int.MaxValue) victim.Deaths++;

            ulong attackerId = 0;
            int attackerKills = 0;
            bool endedMatch = false;
            if (kind == ArenaDeathKind.Kill)
            {
                if (killer.Kills < int.MaxValue) killer.Kills++;
                attackerId = killer.Id;
                attackerKills = killer.Kills;
                if (killer.Kills >= killTarget)
                {
                    MarkEnded(killer.Id, true, true);
                    endedMatch = true;
                }
            }

            ArenaKillResult result = new ArenaKillResult(
                true,
                kind,
                attackerId,
                victim.Id,
                attackerKills,
                victim.Deaths,
                ArenaDeny.None,
                StrikeOutcome.Invalid,
                endedMatch);
            FatalityRecorded?.Invoke(result);
            RaiseEnd();
            return result;
        }

        private static ArenaKillResult RejectKill(ulong attackerId, ulong victimId, ArenaDeny deny, StrikeOutcome block)
        {
            return new ArenaKillResult(
                false,
                ArenaDeathKind.None,
                attackerId,
                victimId,
                0,
                0,
                deny,
                block,
                false);
        }

        private void ResolveClock()
        {
            if (elapsed < timeLimitSeconds) return;

            int bestKills = 0;
            int bestDeaths = 0;
            ulong leaderId = 0;
            int leaders = 0;
            for (int i = 0; i < players.Count; i++)
            {
                Player player = players[i];
                bool better = leaders == 0
                    || player.Kills > bestKills
                    || (player.Kills == bestKills && player.Deaths < bestDeaths);
                if (better)
                {
                    bestKills = player.Kills;
                    bestDeaths = player.Deaths;
                    leaderId = player.Id;
                    leaders = 1;
                    continue;
                }

                if (player.Kills == bestKills && player.Deaths == bestDeaths)
                    leaders++;
            }

            if (leaders == 1)
                MarkEnded(leaderId, true, false);
            else
                MarkEnded(0, false, false);
        }

        private void MarkEnded(ulong winnerId, bool hasWinner, bool wonByKillTarget)
        {
            if (Phase == ArenaPhase.Ended) return;
            Phase = ArenaPhase.Ended;
            outcome = new ArenaMatchOutcome(hasWinner, winnerId, wonByKillTarget, elapsed);
            hasOutcome = true;
            endPending = true;
        }

        private void RaiseEnd()
        {
            if (!endPending) return;
            endPending = false;
            if (Phase != ArenaPhase.Ended) return;
            MatchEnded?.Invoke(outcome);
        }

        private static void Advance(Player player, float deltaTime)
        {
            if (player.IsAlive)
            {
                player.SpawnProtectionRemaining = Decay(player.SpawnProtectionRemaining, deltaTime);
                return;
            }

            player.TimeUntilRespawn = Decay(player.TimeUntilRespawn, deltaTime);
        }

        private static float Decay(float remaining, float deltaTime)
        {
            if (remaining <= 0f) return 0f;
            remaining -= deltaTime;
            return remaining > 0f ? remaining : 0f;
        }

        /// <summary>
        /// A body the participation gate can read. The gate id is not the client id:
        /// <see cref="BugCombatant.Id"/> is an int, and two different clients must not collapse into one bug.
        /// Callers pass 1 and 2 for a real pair, or 1 and 1 when the client ids match, so self still fails in the shared rule.
        /// </summary>
        private static BugCombatant GateBody(int gateId, Player player)
        {
            bool alive = player.IsAlive;
            float protection = alive && player.SpawnProtectionRemaining > 0f ? player.SpawnProtectionRemaining : 0f;
            return new BugCombatant(
                gateId,
                0,
                player.Species,
                LifeStageId.Adult,
                0,
                alive ? 1f : 0f,
                true,
                alive,
                false,
                false,
                false,
                0f,
                protection,
                0f,
                0f,
                0f);
        }

        private static ArenaStanding ToStanding(Player player)
        {
            return new ArenaStanding(
                player.Id,
                player.Species,
                player.Kills,
                player.Deaths,
                player.IsAlive,
                player.IsAlive ? 0f : player.TimeUntilRespawn,
                player.IsAlive && player.SpawnProtectionRemaining > 0f ? player.SpawnProtectionRemaining : 0f);
        }

        private static int CompareStandings(ArenaStanding a, ArenaStanding b)
        {
            int kills = b.Kills.CompareTo(a.Kills);
            if (kills != 0) return kills;
            int deaths = a.Deaths.CompareTo(b.Deaths);
            if (deaths != 0) return deaths;
            return a.PlayerId.CompareTo(b.PlayerId);
        }

        private Player Find(ulong playerId)
        {
            for (int i = 0; i < players.Count; i++)
            {
                if (players[i].Id == playerId) return players[i];
            }

            return null;
        }

        private sealed class Player
        {
            public readonly ulong Id;
            public SpeciesId Species;
            public int Kills;
            public int Deaths;
            public bool IsAlive;
            public float SpawnProtectionRemaining;
            public float TimeUntilRespawn;

            public Player(ulong id, SpeciesId species)
            {
                Id = id;
                Species = species;
                IsAlive = true;
            }
        }
    }
}
