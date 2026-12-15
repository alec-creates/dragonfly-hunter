namespace DragonflyHunter.Core
{
    /// <summary>
    /// A part picked in the arena's pick phase, or a rejection (<see cref="Applied"/> clear, <see cref="Deny"/> says why).
    /// The part goes into its slot and replaces <see cref="ReplacedPartId"/>: one part per slot, no stacking.
    /// <see cref="AutoPicked"/> is a pick the match made because the player ran out of time.
    /// </summary>
    public readonly struct ArenaPickResult
    {
        public readonly bool Applied;
        public readonly ulong PlayerId;
        public readonly PartSlot Slot;
        public readonly string PartId;
        public readonly string ReplacedPartId;
        public readonly bool AutoPicked;
        public readonly ArenaDeny Deny;

        public ArenaPickResult(bool applied, ulong playerId, PartSlot slot, string partId, string replacedPartId,
                               bool autoPicked, ArenaDeny deny)
        {
            Applied = applied;
            PlayerId = playerId;
            Slot = slot;
            PartId = partId ?? "";
            ReplacedPartId = replacedPartId ?? "";
            AutoPicked = autoPicked;
            Deny = deny;
        }
    }
}
