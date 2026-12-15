namespace DragonflyHunter.Core
{
    /// <summary>
    /// Whether one player may damage another right now. Does not change scores.
    /// A lethal bite is still reported with <see cref="ArenaMatch.TryRecordKill"/>.
    /// When <see cref="Allowed"/> is clear and <see cref="Deny"/> is <see cref="ArenaDeny.Participation"/>,
    /// <see cref="Block"/> is the same outcome <see cref="PvpStrikeRules"/> would return for that life and shield.
    /// </summary>
    public readonly struct ArenaStrikeAuthorization
    {
        public readonly bool Allowed;
        public readonly ArenaDeny Deny;
        public readonly StrikeOutcome Block;

        public ArenaStrikeAuthorization(bool allowed, ArenaDeny deny, StrikeOutcome block)
        {
            Allowed = allowed;
            Deny = deny;
            Block = block;
        }
    }
}
