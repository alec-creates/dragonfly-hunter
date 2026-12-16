using System.Collections.Generic;
using DragonflyHunter.Core;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// The Arena match as this machine knows it: the host's <see cref="ArenaMatch"/> written into one state message
    /// (<see cref="Write"/>) and read back on every machine, the host included (<see cref="Read"/>), so all screens draw
    /// from the same snapshot. Clocks keep counting down locally between messages. Plain C#.
    /// </summary>
    public sealed class ArenaView
    {
        private readonly List<ArenaPlayerView> players = new List<ArenaPlayerView>(8);
        private float phaseRemaining;
        private float receivedAt = -1f;

        public bool HasState => receivedAt >= 0f;
        public ArenaPhase Phase { get; private set; }
        public int Round { get; private set; }
        public int RoundsToWin { get; private set; } = ArenaSettings.DefaultRoundsToWin;
        public float RoundTimeSeconds { get; private set; } = ArenaSettings.DefaultRoundTimeSeconds;
        public float PickSeconds { get; private set; } = ArenaSettings.DefaultPickSeconds;
        /// <summary>How players get their parts this match, chosen by the host in the lobby.</summary>
        public ArenaBuildMode BuildMode { get; private set; }
        public bool HasRoundResult { get; private set; }
        public ArenaRoundResult LastRound { get; private set; }
        public bool HasOutcome { get; private set; }
        public ArenaMatchOutcome Outcome { get; private set; }

        /// <summary>Joined players, best first (round wins, then kills).</summary>
        public IReadOnlyList<ArenaPlayerView> Players => players;

        /// <summary>Seconds left on the phase clock, counted down since the last message.</summary>
        public float PhaseRemaining => HasState ? Mathf.Max(0f, phaseRemaining - (Time.unscaledTime - receivedAt)) : 0f;

        public ArenaPlayerView Find(ulong id)
        {
            for (int i = 0; i < players.Count; i++)
                if (players[i].Id == id) return players[i];
            return null;
        }

        public string NameOf(ulong id)
        {
            ArenaPlayerView player = Find(id);
            return player != null ? player.Name : "Player";
        }

        public void Clear()
        {
            players.Clear();
            receivedAt = -1f;
            HasRoundResult = false;
            HasOutcome = false;
            Phase = ArenaPhase.Waiting;
            Round = 0;
            BuildMode = ArenaSettings.DefaultBuildMode;
        }

        /// <summary>Host: the match, names, rematch votes and offers, ready to send.</summary>
        public static void Write(FastBufferWriter writer, ArenaMatch match, IReadOnlyDictionary<ulong, string> names,
                                 ICollection<ulong> rematchVotes, List<ArenaStanding> standings, List<string> scratch)
        {
            writer.WriteValueSafe((byte)match.Phase);
            writer.WriteValueSafe(match.Round);
            writer.WriteValueSafe(match.PhaseTimeRemaining);
            writer.WriteValueSafe(match.RoundsToWin);
            writer.WriteValueSafe(match.RoundTimeSeconds);
            writer.WriteValueSafe(match.PickSeconds);
            writer.WriteValueSafe((byte)match.BuildMode);

            bool hasRound = match.TryGetRoundResult(out ArenaRoundResult round);
            writer.WriteValueSafe(hasRound);
            writer.WriteValueSafe(round.Round);
            writer.WriteValueSafe(round.HasWinner);
            writer.WriteValueSafe(round.WinnerId);
            writer.WriteValueSafe(round.ByTimeout);
            writer.WriteValueSafe(round.EndedMatch);

            bool hasOutcome = match.TryGetOutcome(out ArenaMatchOutcome outcome);
            writer.WriteValueSafe(hasOutcome);
            writer.WriteValueSafe(outcome.HasWinner);
            writer.WriteValueSafe(outcome.WinnerId);
            writer.WriteValueSafe(outcome.RoundsPlayed);
            writer.WriteValueSafe(outcome.ByForfeit);

            match.CopyStandings(standings);
            writer.WriteValueSafe(standings.Count);
            for (int i = 0; i < standings.Count; i++)
            {
                ArenaStanding s = standings[i];
                writer.WriteValueSafe(s.PlayerId);
                writer.WriteValueSafe((int)s.Species);
                writer.WriteValueSafe(s.RoundWins);
                writer.WriteValueSafe(s.Kills);
                writer.WriteValueSafe(s.Deaths);
                writer.WriteValueSafe(s.IsAlive);
                writer.WriteValueSafe(s.HealthFraction);
                writer.WriteValueSafe(s.SpawnProtectionRemaining);
                writer.WriteValueSafe(s.HasPicked);
                writer.WriteValueSafe(s.LostLastRound);
                writer.WriteValueSafe(rematchVotes.Contains(s.PlayerId));
                writer.WriteValueSafe(names.TryGetValue(s.PlayerId, out string name) ? name : "Player");
                match.CopyBuildIds(s.PlayerId, scratch);
                writer.WriteValueSafe(string.Join(PartBuildSync.Separator.ToString(), scratch));
                match.CopyOffer(s.PlayerId, scratch);
                writer.WriteValueSafe(string.Join(PartBuildSync.Separator.ToString(), scratch));
            }
        }

        public void Read(FastBufferReader reader)
        {
            reader.ReadValueSafe(out byte phase);
            reader.ReadValueSafe(out int round);
            reader.ReadValueSafe(out float remaining);
            reader.ReadValueSafe(out int roundsToWin);
            reader.ReadValueSafe(out float roundTime);
            reader.ReadValueSafe(out float pickSeconds);
            reader.ReadValueSafe(out byte buildMode);

            reader.ReadValueSafe(out bool hasRound);
            reader.ReadValueSafe(out int resultRound);
            reader.ReadValueSafe(out bool roundHasWinner);
            reader.ReadValueSafe(out ulong roundWinner);
            reader.ReadValueSafe(out bool byTimeout);
            reader.ReadValueSafe(out bool endedMatch);

            reader.ReadValueSafe(out bool hasOutcome);
            reader.ReadValueSafe(out bool outcomeHasWinner);
            reader.ReadValueSafe(out ulong outcomeWinner);
            reader.ReadValueSafe(out int roundsPlayed);
            reader.ReadValueSafe(out bool byForfeit);

            Phase = (ArenaPhase)phase;
            Round = round;
            phaseRemaining = remaining;
            RoundsToWin = roundsToWin;
            RoundTimeSeconds = roundTime;
            PickSeconds = pickSeconds;
            BuildMode = (ArenaBuildMode)buildMode;
            HasRoundResult = hasRound;
            LastRound = new ArenaRoundResult(resultRound, roundHasWinner, roundWinner, byTimeout, endedMatch);
            HasOutcome = hasOutcome;
            Outcome = new ArenaMatchOutcome(outcomeHasWinner, outcomeWinner, roundsPlayed, byForfeit);

            reader.ReadValueSafe(out int count);
            while (players.Count < count) players.Add(new ArenaPlayerView());
            if (players.Count > count) players.RemoveRange(count, players.Count - count);
            for (int i = 0; i < count; i++)
            {
                ArenaPlayerView p = players[i];
                reader.ReadValueSafe(out p.Id);
                reader.ReadValueSafe(out int species);
                p.Species = (SpeciesId)species;
                reader.ReadValueSafe(out p.RoundWins);
                reader.ReadValueSafe(out p.Kills);
                reader.ReadValueSafe(out p.Deaths);
                reader.ReadValueSafe(out p.IsAlive);
                reader.ReadValueSafe(out p.Health);
                reader.ReadValueSafe(out p.SpawnProtection);
                reader.ReadValueSafe(out p.HasPicked);
                reader.ReadValueSafe(out p.LostLastRound);
                reader.ReadValueSafe(out p.WantsRematch);
                reader.ReadValueSafe(out string name);
                p.Name = name;
                reader.ReadValueSafe(out string build);
                p.Build = PartBuildSync.Split(build);
                reader.ReadValueSafe(out string offer);
                p.Offer = PartBuildSync.Split(offer);
            }
            receivedAt = Time.unscaledTime;
        }
    }
}
