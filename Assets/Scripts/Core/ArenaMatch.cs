using System;
using System.Collections.Generic;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// One PvP arena match: a round-based draft, best of five by default. The host owns the instance: there is no static match.
    /// Player ids are network client ids (<see cref="ulong"/>, and 0 is legal). Species is <see cref="SpeciesId"/>.
    /// <para>
    /// Flow: <see cref="TryStart"/> opens round 1 with everyone on their species' default parts. A round is elimination
    /// (no respawns): the last bug standing wins it. If the round clock runs out, <see cref="ArenaSettings.TimeoutRule"/>
    /// settles it from the health the host reports with <see cref="ReportHealth"/>. After the round results card
    /// (<see cref="ArenaPhase.RoundOver"/>) comes a pick phase: each player is offered a few random special (non-default)
    /// parts and picks one, which replaces whatever is in that slot. Players who lost the round get the catch-up count.
    /// Any part can be offered, and the complexity budget and foreign-part cap do not
    /// apply here; each part keeps its trade-offs. Health resets every round and builds carry through the match.
    /// The first player to <see cref="ArenaSettings.RoundsToWin"/> round wins takes the match. <see cref="Rematch"/>
    /// goes back to the lobby with builds back on the defaults.
    /// </para>
    /// <para>
    /// That is <see cref="ArenaBuildMode.Draft"/>. Matches start in <see cref="ArenaSettings.BuildMode"/>, which defaults to
    /// <see cref="ArenaBuildMode.Presets"/> (each player picks a fixed build with <see cref="TryChoosePreset"/>); the host
    /// can switch between the Draft, Presets and <see cref="ArenaBuildMode.Normalized"/>
    /// (each player builds freely with <see cref="TrySetLoadout"/>, under the complexity budget and foreign-part
    /// cap) while in the lobby. Those modes skip the pick phase: the round results card leads straight to the next round,
    /// and the chosen build carries through the match and into a rematch.
    /// </para>
    /// <para>
    /// Advance the clocks with <see cref="Tick"/> after resolving this frame's strikes, passing seconds elapsed.
    /// Call <see cref="TryAuthorizeStrike"/> before applying damage, <see cref="TryRecordKill"/> when a bite kills,
    /// and <see cref="TryRecordEnvironmentDeath"/> for a hazard. Hitting yourself is not damage: record it with
    /// <see cref="TryRecordKill"/> of the same id (an elimination, no kill credit).
    /// A shielded or eliminated player is rejected by <see cref="PvpStrikeRules.TryGetParticipationBlock"/>, the same gate
    /// as a marsh bite, so arena scoring cannot disagree with combat about spawn protection.
    /// Offers and auto-picks come from one seeded random, so a match replays the same from the same seed and calls.
    /// Return values are what the host replicates. The events fire with that same result for host-local UI.
    /// </para>
    /// </summary>
    public sealed class ArenaMatch
    {
        public const int MinPlayers = 2;
        private const float HealthTieEpsilon = 0.0001f;

        private readonly int roundsToWin;
        private readonly float roundTimeSeconds;
        private readonly float pickSeconds;
        private readonly float roundResultSeconds;
        private readonly float spawnProtectionSeconds;
        private readonly int offerCount;
        private readonly int catchUpOfferCount;
        private readonly int maxRounds;
        private readonly ArenaTimeoutRule timeoutRule;
        private ArenaBuildMode buildMode;
        private readonly Random random;
        private readonly List<Player> players = new List<Player>(8);
        private readonly List<CatalogPart> pool = new List<CatalogPart>(32);

        private ArenaRoundResult lastRound;
        private bool hasLastRound;
        private ArenaMatchOutcome outcome;
        private bool hasOutcome;

        public ArenaMatch(ArenaSettings settings, int seed)
        {
            if (settings == null) throw new ArgumentNullException(nameof(settings));
            settings.Validate();
            roundsToWin = settings.RoundsToWin;
            roundTimeSeconds = settings.RoundTimeSeconds;
            pickSeconds = settings.PickSeconds;
            roundResultSeconds = settings.RoundResultSeconds;
            spawnProtectionSeconds = settings.SpawnProtectionSeconds;
            offerCount = settings.OfferCount;
            catchUpOfferCount = settings.CatchUpOfferCount;
            maxRounds = settings.MaxRounds;
            timeoutRule = settings.TimeoutRule;
            buildMode = settings.BuildMode;
            random = new Random(seed);
        }

        public ArenaPhase Phase { get; private set; } = ArenaPhase.Waiting;
        /// <summary>The round being fought, or just fought. 0 in the lobby.</summary>
        public int Round { get; private set; }
        /// <summary>Seconds left on the current phase's clock: the round, the results card, or the pick phase.</summary>
        public float PhaseTimeRemaining { get; private set; }
        public int PlayerCount => players.Count;
        public int RoundsToWin => roundsToWin;
        public float RoundTimeSeconds => roundTimeSeconds;
        public float PickSeconds => pickSeconds;
        public float RoundResultSeconds => roundResultSeconds;
        public float SpawnProtectionSeconds => spawnProtectionSeconds;
        public int MaxRounds => maxRounds;
        public ArenaBuildMode BuildMode => buildMode;

        /// <summary>Bugs still standing this round. Zero outside a round.</summary>
        public int AliveCount
        {
            get
            {
                if (Phase != ArenaPhase.Fighting) return 0;
                int alive = 0;
                for (int i = 0; i < players.Count; i++)
                    if (players[i].IsAlive) alive++;
                return alive;
            }
        }

        /// <summary>A round began (round 1 from <see cref="TryStart"/>, later ones after a pick phase). Argument: the round.</summary>
        public event Action<int> RoundStarted;

        /// <summary>A bug was eliminated (kill, self, or environment). Rejections do not raise this.</summary>
        public event Action<ArenaKillResult> Eliminated;

        /// <summary>A round ended, by elimination or by the clock. Raised before <see cref="MatchEnded"/> when it decided the match.</summary>
        public event Action<ArenaRoundResult> RoundEnded;

        /// <summary>The pick phase opened and offers are ready. Argument: the round that follows it.</summary>
        public event Action<int> PickPhaseStarted;

        /// <summary>A player's pick went in (including an auto-pick at the end of the timer).</summary>
        public event Action<ArenaPickResult> PartPicked;

        /// <summary>The match just ended. <see cref="TryGetOutcome"/> returns the same value.</summary>
        public event Action<ArenaMatchOutcome> MatchEnded;

        // ---------- Roster ----------

        /// <summary>The species a player asking for <paramref name="requested"/> gets: nobody plays the moth, so it becomes a dragonfly.</summary>
        public static SpeciesId PlayableSpecies(SpeciesId requested) =>
            requested == SpeciesId.Moth ? SpeciesId.Dragonfly : requested;

        /// <summary>
        /// Adds a player on their species' default parts. In the lobby they are ready for round 1; mid-match they sit out
        /// the round being fought and count as having lost it, so they get catch-up offers at the next pick phase.
        /// A moth joins as a dragonfly (<see cref="PlayableSpecies"/>).
        /// </summary>
        public bool TryJoin(ulong playerId, SpeciesId species)
        {
            species = PlayableSpecies(species);
            if (Phase == ArenaPhase.Ended) return false;
            if (SpeciesCatalog.Get(species) == null) return false;
            if (Find(playerId) != null) return false;

            var player = new Player(playerId, species, buildMode);
            bool inMatch = Phase != ArenaPhase.Waiting;
            player.IsAlive = !inMatch;
            player.Health = inMatch ? 0f : 1f;
            player.LostLastRound = inMatch;
            players.Add(player);
            if (Phase == ArenaPhase.Picking) FillOffer(player);
            return true;
        }

        /// <summary>
        /// Removes a player. Leaving mid-round counts as being out of that round, so it can end it. A match left with fewer
        /// than <see cref="MinPlayers"/> ends by forfeit, won by whoever is left.
        /// </summary>
        public bool TryLeave(ulong playerId)
        {
            int index = IndexOf(playerId);
            if (index < 0) return false;
            players.RemoveAt(index);

            if (Phase == ArenaPhase.Waiting || Phase == ArenaPhase.Ended) return true;
            if (players.Count < MinPlayers)
            {
                EndByForfeit();
                return true;
            }
            if (Phase == ArenaPhase.Fighting) ResolveIfDecided();
            else if (Phase == ArenaPhase.Picking && EveryonePicked()) StartRound();
            return true;
        }

        /// <summary>Species is locked when the match starts, so a kill stays with the bug they spawned. Resets the build.</summary>
        public bool TrySetSpecies(ulong playerId, SpeciesId species)
        {
            species = PlayableSpecies(species);
            if (Phase != ArenaPhase.Waiting) return false;
            if (SpeciesCatalog.Get(species) == null) return false;
            Player player = Find(playerId);
            if (player == null) return false;
            player.Species = species;
            player.ResetLoadout(buildMode);
            player.ResetBuild();
            return true;
        }

        // ---------- Build mode and lobby builds ----------

        /// <summary>
        /// Host: switches how players get their parts. Only in the lobby or after a match (before the rematch). Every
        /// player's build goes back to the new mode's start: defaults, or the first preset.
        /// </summary>
        public ArenaDeny TrySetBuildMode(ArenaBuildMode mode)
        {
            if (!Enum.IsDefined(typeof(ArenaBuildMode), mode)) return ArenaDeny.WrongBuildMode;
            if (!InLobby) return ArenaDeny.MatchInProgress;
            if (mode == buildMode) return ArenaDeny.None;
            buildMode = mode;
            for (int i = 0; i < players.Count; i++)
            {
                players[i].ResetLoadout(mode);
                players[i].ResetBuild();
            }
            return ArenaDeny.None;
        }

        /// <summary>Presets mode: puts preset <paramref name="index"/> of the player's species on their bug, in the lobby.</summary>
        public ArenaDeny TryChoosePreset(ulong playerId, int index)
        {
            if (buildMode != ArenaBuildMode.Presets) return ArenaDeny.WrongBuildMode;
            if (!InLobby) return ArenaDeny.MatchInProgress;
            Player player = Find(playerId);
            if (player == null) return ArenaDeny.UnknownPlayer;
            ArenaPreset preset = ArenaPresets.Get(player.Species, index);
            if (preset == null) return ArenaDeny.UnknownPreset;
            player.SetLoadout(ArenaPresets.Resolve(player.Species, preset).Build);
            player.ResetBuild();
            return ArenaDeny.None;
        }

        /// <summary>
        /// Normalized mode: the player's own build, in the lobby. Every part is available, but the budget rules apply (one
        /// part per slot, fit, the complexity budget and the foreign-part cap); a part that breaks them goes back to the
        /// default and is listed on <paramref name="result"/>. Null result when the call was refused.
        /// </summary>
        public ArenaDeny TrySetLoadout(ulong playerId, IReadOnlyList<string> partIds, out PartBuildResult result)
        {
            result = null;
            if (buildMode != ArenaBuildMode.Normalized) return ArenaDeny.WrongBuildMode;
            if (!InLobby) return ArenaDeny.MatchInProgress;
            Player player = Find(playerId);
            if (player == null) return ArenaDeny.UnknownPlayer;
            result = NormalizedBuild(player.Species, partIds);
            player.SetLoadout(result.Build);
            player.ResetBuild();
            return ArenaDeny.None;
        }

        /// <summary>
        /// A build under the budget rules, from every part: what Normalized mode and the presets use. Any machine
        /// can call it, so a client's build screen shows the same result the host will apply.
        /// </summary>
        public static PartBuildResult NormalizedBuild(SpeciesId species, IReadOnlyList<string> partIds) =>
            PartsEvolutionService.Resolve(species, partIds);

        /// <summary>Builds can change: the lobby, or a finished match waiting for its rematch.</summary>
        private bool InLobby => Phase == ArenaPhase.Waiting || Phase == ArenaPhase.Ended;

        /// <summary>Starts round 1 from the lobby with at least <see cref="MinPlayers"/> players.</summary>
        public bool TryStart()
        {
            if (Phase != ArenaPhase.Waiting) return false;
            if (players.Count < MinPlayers) return false;

            hasLastRound = false;
            hasOutcome = false;
            Round = 0;
            for (int i = 0; i < players.Count; i++)
            {
                Player player = players[i];
                player.RoundWins = 0;
                player.Kills = 0;
                player.Deaths = 0;
                player.LostLastRound = false;
            }

            StartRound();
            return true;
        }

        /// <summary>
        /// Back to the lobby. Roster and species stay; round wins, kills and the last outcome do not. Draft builds go
        /// back to the defaults; a chosen preset or normalized build stays.
        /// </summary>
        public void Rematch()
        {
            Phase = ArenaPhase.Waiting;
            Round = 0;
            PhaseTimeRemaining = 0f;
            hasLastRound = false;
            hasOutcome = false;
            lastRound = default;
            outcome = default;
            for (int i = 0; i < players.Count; i++)
            {
                Player player = players[i];
                player.RoundWins = 0;
                player.Kills = 0;
                player.Deaths = 0;
                player.IsAlive = true;
                player.Health = 1f;
                player.SpawnProtectionRemaining = 0f;
                player.HasPicked = false;
                player.LostLastRound = false;
                player.Offer.Clear();
                player.ResetBuild();
            }
        }

        // ---------- Clock ----------

        /// <summary>
        /// Moves the phase clock and round-start shields. A non-finite or negative delta does nothing, matching
        /// <see cref="BugCombatant.Tick"/>, so a bad frame cannot open a shielded target. A round that runs out of time is
        /// settled by the timeout rule; the results card then gives way to the pick phase, and the pick phase (auto-picking
        /// for anyone who has not chosen) to the next round.
        /// </summary>
        public void Tick(float deltaTime)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime <= 0f) return;

            switch (Phase)
            {
                case ArenaPhase.Fighting:
                    for (int i = 0; i < players.Count; i++)
                        players[i].SpawnProtectionRemaining = Decay(players[i].SpawnProtectionRemaining, deltaTime);
                    PhaseTimeRemaining = Decay(PhaseTimeRemaining, deltaTime);
                    if (PhaseTimeRemaining <= 0f) ResolveTimeout();
                    break;
                case ArenaPhase.RoundOver:
                    PhaseTimeRemaining = Decay(PhaseTimeRemaining, deltaTime);
                    if (PhaseTimeRemaining > 0f) break;
                    // Only the draft picks between rounds; presets and normalized builds are fixed for the match.
                    if (buildMode == ArenaBuildMode.Draft) StartPickPhase();
                    else StartRound();
                    break;
                case ArenaPhase.Picking:
                    PhaseTimeRemaining = Decay(PhaseTimeRemaining, deltaTime);
                    if (PhaseTimeRemaining > 0f) break;
                    AutoPickRemaining();
                    StartRound();
                    break;
            }
        }

        /// <summary>
        /// The host's latest reading of a standing bug's health, 0 to 1 (vitality over max). Used only to settle a round
        /// that runs out of time. Ignored outside a round, for an eliminated bug, or for a non-finite value.
        /// </summary>
        public void ReportHealth(ulong playerId, float fraction)
        {
            if (Phase != ArenaPhase.Fighting || float.IsNaN(fraction) || float.IsInfinity(fraction)) return;
            Player player = Find(playerId);
            if (player == null || !player.IsAlive) return;
            player.Health = fraction < 0f ? 0f : fraction > 1f ? 1f : fraction;
        }

        // ---------- Combat ----------

        public ArenaStrikeAuthorization TryAuthorizeStrike(ulong attackerId, ulong victimId)
        {
            if (Phase != ArenaPhase.Fighting)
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
        /// Eliminates <paramref name="victimId"/> for the rest of the round and credits the kill. The same id on both sides is
        /// a self-kill: out of the round, no kill credit, even while shielded. A shielded or eliminated attacker, or a
        /// shielded or eliminated victim, changes nothing.
        /// </summary>
        public ArenaKillResult TryRecordKill(ulong attackerId, ulong victimId)
        {
            if (Phase != ArenaPhase.Fighting)
                return Reject(attackerId, victimId, ArenaDeny.MatchNotRunning, StrikeOutcome.Invalid);

            Player attacker = Find(attackerId);
            if (attacker == null)
                return Reject(attackerId, victimId, ArenaDeny.UnknownPlayer, StrikeOutcome.Invalid);

            if (attackerId == victimId)
            {
                if (!attacker.IsAlive)
                    return Reject(attackerId, victimId, ArenaDeny.Participation, StrikeOutcome.DefenderDead);
                return Eliminate(attacker, null, ArenaDeathKind.Self);
            }

            Player victim = Find(victimId);
            if (victim == null)
                return Reject(attackerId, victimId, ArenaDeny.UnknownPlayer, StrikeOutcome.Invalid);

            if (PvpStrikeRules.TryGetParticipationBlock(GateBody(1, attacker), GateBody(2, victim), out StrikeOutcome block))
                return Reject(attackerId, victimId, ArenaDeny.Participation, block);

            return Eliminate(victim, attacker, ArenaDeathKind.Kill);
        }

        /// <summary>
        /// A hazard or the world. Out of the round, no kill. Spawn protection does not stop it.
        /// An already eliminated player is rejected, so a body cannot be scored twice.
        /// </summary>
        public ArenaKillResult TryRecordEnvironmentDeath(ulong victimId)
        {
            if (Phase != ArenaPhase.Fighting)
                return Reject(0, victimId, ArenaDeny.MatchNotRunning, StrikeOutcome.Invalid);

            Player victim = Find(victimId);
            if (victim == null)
                return Reject(0, victimId, ArenaDeny.UnknownPlayer, StrikeOutcome.Invalid);
            if (!victim.IsAlive)
                return Reject(0, victimId, ArenaDeny.Participation, StrikeOutcome.DefenderDead);

            return Eliminate(victim, null, ArenaDeathKind.Environment);
        }

        // ---------- Pick phase ----------

        /// <summary>
        /// Puts one of this player's offered parts on their bug, replacing the part in its slot. One pick per pick phase.
        /// When the last player picks, the next round starts at once.
        /// </summary>
        public ArenaPickResult TryPick(ulong playerId, string partId)
        {
            if (Phase != ArenaPhase.Picking) return RejectPick(playerId, partId, ArenaDeny.MatchNotRunning);
            Player player = Find(playerId);
            if (player == null) return RejectPick(playerId, partId, ArenaDeny.UnknownPlayer);
            if (player.HasPicked) return RejectPick(playerId, partId, ArenaDeny.AlreadyPicked);

            CatalogPart part = null;
            for (int i = 0; i < player.Offer.Count; i++)
            {
                if (player.Offer[i].Id != partId) continue;
                part = player.Offer[i];
                break;
            }
            if (part == null) return RejectPick(playerId, partId, ArenaDeny.NotOffered);

            ArenaPickResult result = ApplyPick(player, part, false);
            if (EveryonePicked()) StartRound();
            return result;
        }

        /// <summary>
        /// Fills <paramref name="into"/> with this player's offered part ids for the open pick phase (empty otherwise).
        /// Returns false for an unknown player.
        /// </summary>
        public bool CopyOffer(ulong playerId, List<string> into)
        {
            if (into == null) throw new ArgumentNullException(nameof(into));
            into.Clear();
            Player player = Find(playerId);
            if (player == null) return false;
            if (Phase != ArenaPhase.Picking) return true;
            for (int i = 0; i < player.Offer.Count; i++) into.Add(player.Offer[i].Id);
            return true;
        }

        /// <summary>The part ids this player's bug wears now, in slot order. Returns false for an unknown player.</summary>
        public bool CopyBuildIds(ulong playerId, List<string> into)
        {
            if (into == null) throw new ArgumentNullException(nameof(into));
            into.Clear();
            Player player = Find(playerId);
            if (player == null) return false;
            for (int i = 0; i < player.Build.Length; i++) into.Add(player.Build[i].Id);
            return true;
        }

        /// <summary>This player's build as gameplay reads it: stats, abilities and trade-offs, with no budget applied.</summary>
        public bool TryGetBuild(ulong playerId, out PartBuild build)
        {
            Player player = Find(playerId);
            if (player == null)
            {
                build = null;
                return false;
            }

            build = new PartBuild(player.Species, (CatalogPart[])player.Build.Clone());
            return true;
        }

        /// <summary>
        /// An arena build from replicated ids, for a machine that is not the host: one part per slot, every part must exist
        /// and fit the body, and any slot left empty (or asked twice) wears the species default. The complexity
        /// budget and the foreign-part cap do not apply in the arena.
        /// </summary>
        public static PartBuild BuildFromIds(SpeciesId species, IReadOnlyList<string> partIds)
        {
            if (SpeciesCatalog.Get(species) == null) throw new ArgumentOutOfRangeException(nameof(species));
            var parts = new CatalogPart[PartCatalog.SlotCount];
            int count = partIds == null ? 0 : partIds.Count;
            for (int i = 0; i < count; i++)
            {
                CatalogPart part = PartCatalog.Get(partIds[i]);
                if (part == null || !part.FitsSpecies(species) || parts[(int)part.Slot] != null) continue;
                parts[(int)part.Slot] = part;
            }
            for (int i = 0; i < parts.Length; i++)
                if (parts[i] == null) parts[i] = PartCatalog.GetDefault(species, (PartSlot)i);
            return new PartBuild(species, parts);
        }

        // ---------- Reads ----------

        public bool TryGetOutcome(out ArenaMatchOutcome matchOutcome)
        {
            matchOutcome = outcome;
            return hasOutcome;
        }

        /// <summary>The round that ended last, for the round results card. False before any round has ended.</summary>
        public bool TryGetRoundResult(out ArenaRoundResult result)
        {
            result = lastRound;
            return hasLastRound;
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

        public bool IsSpawnProtected(ulong playerId)
        {
            Player player = Find(playerId);
            return player != null && player.IsAlive && player.SpawnProtectionRemaining > 0f;
        }

        /// <summary>
        /// Fills <paramref name="into"/> with every joined player, best first: more round wins, then more kills, then fewer
        /// deaths, then client id. The id key only stabilizes the board. Reuse the list. The sort itself does not allocate.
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

        // ---------- Flow ----------

        private void StartRound()
        {
            Round++;
            Phase = ArenaPhase.Fighting;
            PhaseTimeRemaining = roundTimeSeconds;
            for (int i = 0; i < players.Count; i++)
            {
                Player player = players[i];
                player.IsAlive = true;
                player.Health = 1f;
                player.SpawnProtectionRemaining = spawnProtectionSeconds;
                player.HasPicked = false;
                player.Offer.Clear();
            }

            RoundStarted?.Invoke(Round);
        }

        private ArenaKillResult Eliminate(Player victim, Player killer, ArenaDeathKind kind)
        {
            victim.IsAlive = false;
            victim.Health = 0f;
            victim.SpawnProtectionRemaining = 0f;
            if (victim.Deaths < int.MaxValue) victim.Deaths++;

            ulong attackerId = 0;
            int attackerKills = 0;
            if (kind == ArenaDeathKind.Kill)
            {
                if (killer.Kills < int.MaxValue) killer.Kills++;
                attackerId = killer.Id;
                attackerKills = killer.Kills;
            }

            int alive = AliveCount;
            var result = new ArenaKillResult(true, kind, attackerId, victim.Id, attackerKills, ArenaDeny.None,
                StrikeOutcome.Invalid, alive <= 1);
            Eliminated?.Invoke(result);
            if (Phase == ArenaPhase.Fighting) ResolveIfDecided();
            return result;
        }

        /// <summary>One bug standing wins the round; none standing (a shared hazard) is a drawn round.</summary>
        private void ResolveIfDecided()
        {
            Player last = null;
            int alive = 0;
            for (int i = 0; i < players.Count; i++)
            {
                if (!players[i].IsAlive) continue;
                alive++;
                last = players[i];
            }

            if (alive > 1) return;
            EndRound(alive == 1 ? last : null, false);
        }

        private void ResolveTimeout()
        {
            if (timeoutRule == ArenaTimeoutRule.Draw)
            {
                EndRound(null, true);
                return;
            }

            Player best = null;
            bool tied = false;
            for (int i = 0; i < players.Count; i++)
            {
                Player player = players[i];
                if (!player.IsAlive) continue;
                if (best == null || player.Health > best.Health + HealthTieEpsilon)
                {
                    best = player;
                    tied = false;
                }
                else if (player.Health >= best.Health - HealthTieEpsilon)
                {
                    tied = true;
                }
            }

            EndRound(tied ? null : best, true);
        }

        /// <summary>
        /// Scores the round. On a win everyone else lost it and earns catch-up offers; a drawn round gives nobody a win
        /// and nobody catch-up, since nobody fell behind.
        /// </summary>
        private void EndRound(Player winner, bool byTimeout)
        {
            if (winner != null && winner.RoundWins < int.MaxValue) winner.RoundWins++;
            for (int i = 0; i < players.Count; i++)
                players[i].LostLastRound = winner != null && players[i] != winner;

            bool matchOver = false;
            bool hasMatchWinner = false;
            ulong matchWinner = 0;
            if (winner != null && winner.RoundWins >= roundsToWin)
            {
                matchOver = true;
                hasMatchWinner = true;
                matchWinner = winner.Id;
            }
            else if (Round >= maxRounds)
            {
                matchOver = true;
                hasMatchWinner = TryFindRoundLeader(out matchWinner);
            }

            lastRound = new ArenaRoundResult(Round, winner != null, winner != null ? winner.Id : 0, byTimeout, matchOver);
            hasLastRound = true;

            if (matchOver)
            {
                Phase = ArenaPhase.Ended;
                PhaseTimeRemaining = 0f;
                outcome = new ArenaMatchOutcome(hasMatchWinner, matchWinner, Round, false);
                hasOutcome = true;
                RoundEnded?.Invoke(lastRound);
                MatchEnded?.Invoke(outcome);
                return;
            }

            Phase = ArenaPhase.RoundOver;
            PhaseTimeRemaining = roundResultSeconds;
            RoundEnded?.Invoke(lastRound);
        }

        private bool TryFindRoundLeader(out ulong leaderId)
        {
            leaderId = 0;
            int best = -1;
            int leaders = 0;
            for (int i = 0; i < players.Count; i++)
            {
                int wins = players[i].RoundWins;
                if (wins > best)
                {
                    best = wins;
                    leaderId = players[i].Id;
                    leaders = 1;
                }
                else if (wins == best)
                {
                    leaders++;
                }
            }

            return leaders == 1;
        }

        private void EndByForfeit()
        {
            Phase = ArenaPhase.Ended;
            PhaseTimeRemaining = 0f;
            bool hasWinner = players.Count == 1;
            outcome = new ArenaMatchOutcome(hasWinner, hasWinner ? players[0].Id : 0, Round, true);
            hasOutcome = true;
            MatchEnded?.Invoke(outcome);
        }

        private void StartPickPhase()
        {
            Phase = ArenaPhase.Picking;
            PhaseTimeRemaining = pickSeconds;
            for (int i = 0; i < players.Count; i++)
            {
                players[i].HasPicked = false;
                FillOffer(players[i]);
            }

            PickPhaseStarted?.Invoke(Round + 1);
        }

        /// <summary>
        /// Draws this player's offer: special parts that fit the body and are not already worn, shuffled, taking one per
        /// slot first so an offer is a real choice between slots, and only repeating a slot when the pool runs short.
        /// </summary>
        private void FillOffer(Player player)
        {
            player.Offer.Clear();
            pool.Clear();
            for (int i = 0; i < PartCatalog.All.Length; i++)
            {
                CatalogPart part = PartCatalog.All[i];
                if (part.IsDefault || !part.FitsSpecies(player.Species) || player.Build[(int)part.Slot] == part) continue;
                pool.Add(part);
            }

            for (int i = pool.Count - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                CatalogPart swap = pool[i];
                pool[i] = pool[j];
                pool[j] = swap;
            }

            int count = player.LostLastRound ? catchUpOfferCount : offerCount;
            for (int i = 0; i < pool.Count && player.Offer.Count < count; i++)
            {
                if (OfferHasSlot(player, pool[i].Slot)) continue;
                player.Offer.Add(pool[i]);
            }
            for (int i = 0; i < pool.Count && player.Offer.Count < count; i++)
            {
                if (player.Offer.Contains(pool[i])) continue;
                player.Offer.Add(pool[i]);
            }
        }

        private static bool OfferHasSlot(Player player, PartSlot slot)
        {
            for (int i = 0; i < player.Offer.Count; i++)
                if (player.Offer[i].Slot == slot) return true;
            return false;
        }

        private void AutoPickRemaining()
        {
            for (int i = 0; i < players.Count; i++)
            {
                Player player = players[i];
                if (player.HasPicked || player.Offer.Count == 0) continue;
                ApplyPick(player, player.Offer[random.Next(player.Offer.Count)], true);
            }
        }

        private ArenaPickResult ApplyPick(Player player, CatalogPart part, bool auto)
        {
            int slot = (int)part.Slot;
            string replaced = player.Build[slot].Id;
            player.Build[slot] = part;
            player.HasPicked = true;
            var result = new ArenaPickResult(true, player.Id, part.Slot, part.Id, replaced, auto, ArenaDeny.None);
            PartPicked?.Invoke(result);
            return result;
        }

        private bool EveryonePicked()
        {
            for (int i = 0; i < players.Count; i++)
                if (!players[i].HasPicked && players[i].Offer.Count > 0) return false;
            return true;
        }

        private static ArenaPickResult RejectPick(ulong playerId, string partId, ArenaDeny deny) =>
            new ArenaPickResult(false, playerId, default, partId, "", false, deny);

        private static ArenaKillResult Reject(ulong attackerId, ulong victimId, ArenaDeny deny, StrikeOutcome block) =>
            new ArenaKillResult(false, ArenaDeathKind.None, attackerId, victimId, 0, deny, block, false);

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

        private ArenaStanding ToStanding(Player player)
        {
            bool fighting = Phase == ArenaPhase.Fighting;
            return new ArenaStanding(
                player.Id,
                player.Species,
                player.RoundWins,
                player.Kills,
                player.Deaths,
                player.IsAlive,
                player.Health,
                fighting && player.IsAlive ? player.SpawnProtectionRemaining : 0f,
                player.HasPicked,
                player.LostLastRound);
        }

        private static int CompareStandings(ArenaStanding a, ArenaStanding b)
        {
            int wins = b.RoundWins.CompareTo(a.RoundWins);
            if (wins != 0) return wins;
            int kills = b.Kills.CompareTo(a.Kills);
            if (kills != 0) return kills;
            int deaths = a.Deaths.CompareTo(b.Deaths);
            if (deaths != 0) return deaths;
            return a.PlayerId.CompareTo(b.PlayerId);
        }

        private Player Find(ulong playerId)
        {
            int index = IndexOf(playerId);
            return index >= 0 ? players[index] : null;
        }

        private int IndexOf(ulong playerId)
        {
            for (int i = 0; i < players.Count; i++)
                if (players[i].Id == playerId) return i;
            return -1;
        }

        private sealed class Player
        {
            public readonly ulong Id;
            public readonly CatalogPart[] Build = new CatalogPart[PartCatalog.SlotCount];
            /// <summary>The build each round starts the match from: defaults, a preset, or a normalized build.</summary>
            public readonly CatalogPart[] Loadout = new CatalogPart[PartCatalog.SlotCount];
            public readonly List<CatalogPart> Offer = new List<CatalogPart>(4);
            public SpeciesId Species;
            public int RoundWins;
            public int Kills;
            public int Deaths;
            public bool IsAlive;
            public float Health = 1f;
            public float SpawnProtectionRemaining;
            public bool HasPicked;
            public bool LostLastRound;

            public Player(ulong id, SpeciesId species, ArenaBuildMode mode)
            {
                Id = id;
                Species = species;
                IsAlive = true;
                ResetLoadout(mode);
                ResetBuild();
            }

            /// <summary>The mode's starting build: the first preset in Presets mode, the species defaults otherwise.</summary>
            public void ResetLoadout(ArenaBuildMode mode)
            {
                ArenaPreset first = mode == ArenaBuildMode.Presets ? ArenaPresets.Get(Species, 0) : null;
                if (first != null)
                {
                    SetLoadout(ArenaPresets.Resolve(Species, first).Build);
                    return;
                }
                for (int i = 0; i < Loadout.Length; i++)
                    Loadout[i] = PartCatalog.GetDefault(Species, (PartSlot)i);
            }

            public void SetLoadout(PartBuild build)
            {
                for (int i = 0; i < Loadout.Length; i++)
                    Loadout[i] = build.PartAt((PartSlot)i);
            }

            public void ResetBuild()
            {
                for (int i = 0; i < Build.Length; i++)
                    Build[i] = Loadout[i];
            }
        }
    }
}
