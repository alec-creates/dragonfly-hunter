namespace DragonflyHunter.Core
{
    /// <summary>
    /// An elimination (a kill, a self-kill, an environment death) or a rejection.
    /// Scores change only when <see cref="Applied"/> is set. <see cref="AttackerId"/> and <see cref="AttackerKills"/>
    /// are the killer's only when <see cref="Kind"/> is <see cref="ArenaDeathKind.Kill"/>; client id 0 is a real player,
    /// so a missing killer is <see cref="KillCredited"/> false, not a zero id.
    /// <see cref="Block"/> is meaningful when <see cref="Deny"/> is <see cref="ArenaDeny.Participation"/>.
    /// <see cref="EndedRound"/> is set when this elimination left one bug (or none) standing.
    /// </summary>
    public readonly struct ArenaKillResult
    {
        public readonly bool Applied;
        public readonly ArenaDeathKind Kind;
        public readonly ulong AttackerId;
        public readonly ulong VictimId;
        /// <summary>The killer's kills over the whole match, this one included.</summary>
        public readonly int AttackerKills;
        public readonly ArenaDeny Deny;
        public readonly StrikeOutcome Block;
        public readonly bool EndedRound;

        public ArenaKillResult(
            bool applied,
            ArenaDeathKind kind,
            ulong attackerId,
            ulong victimId,
            int attackerKills,
            ArenaDeny deny,
            StrikeOutcome block,
            bool endedRound)
        {
            Applied = applied;
            Kind = kind;
            AttackerId = attackerId;
            VictimId = victimId;
            AttackerKills = attackerKills;
            Deny = deny;
            Block = block;
            EndedRound = endedRound;
        }

        public bool KillCredited => Kind == ArenaDeathKind.Kill;
    }
}
