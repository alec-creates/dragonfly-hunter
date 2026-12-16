namespace DragonflyHunter.Core
{
    /// <summary>
    /// How players get their parts in an arena match, chosen by the host in the lobby (the "Arena option" table in
    /// docs/design/parts-evolution.md). Every mode ignores the account's unlocks, so nobody's progression is on the line.
    /// </summary>
    public enum ArenaBuildMode
    {
        /// <summary>Start on the species defaults and draft one special part between rounds (the best-of-five draft).</summary>
        Draft = 0,
        /// <summary>Pick one of a few fixed builds per species (<see cref="ArenaPresets"/>) in the lobby. No draft.</summary>
        Presets = 1,
        /// <summary>
        /// Build freely in the lobby from every part, under the marsh rules (complexity budget, foreign-part cap). No draft.
        /// </summary>
        Normalized = 2,
    }
}
