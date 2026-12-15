namespace DragonflyHunter.Core
{
    /// <summary>
    /// A kill, a self-kill, an environment death, or a rejection.
    /// Scores change only when <see cref="Applied"/> is set. <see cref="AttackerId"/> and <see cref="AttackerKills"/>
    /// are the killer's only when <see cref="Kind"/> is <see cref="ArenaDeathKind.Kill"/>; client id 0 is a real player,
    /// so a missing killer is <see cref="KillCredited"/> false, not a zero id.
    /// <see cref="Block"/> is meaningful when <see cref="Deny"/> is <see cref="ArenaDeny.Participation"/>.
    /// </summary>
    public readonly struct ArenaKillResult
    {
        public readonly bool Applied;
        public readonly ArenaDeathKind Kind;
        public readonly ulong AttackerId;
        public readonly ulong VictimId;
        public readonly int AttackerKills;
        public readonly int VictimDeaths;
        public readonly ArenaDeny Deny;
        public readonly StrikeOutcome Block;
        public readonly bool EndedMatch;

        public ArenaKillResult(
            bool applied,
            ArenaDeathKind kind,
            ulong attackerId,
            ulong victimId,
            int attackerKills,
            int victimDeaths,
            ArenaDeny deny,
            StrikeOutcome block,
            bool endedMatch)
        {
            Applied = applied;
            Kind = kind;
            AttackerId = attackerId;
            VictimId = victimId;
            AttackerKills = attackerKills;
            VictimDeaths = victimDeaths;
            Deny = deny;
            Block = block;
            EndedMatch = endedMatch;
        }

        public bool KillCredited => Kind == ArenaDeathKind.Kill;
    }
}
