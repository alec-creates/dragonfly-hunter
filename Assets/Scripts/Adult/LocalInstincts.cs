using DragonflyHunter.Core;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// What the local player's active instinct (<see cref="GameSession.ActiveInstinct"/>) does to its dragonfly right now,
    /// as multipliers that are 1 without a session, in the Arena, or with another instinct.
    /// </summary>
    public static class LocalInstincts
    {
        private static InstinctId Active => GameSession.Exists ? GameSession.Instance.ActiveInstinct : InstinctId.None;

        public static float PerchRegenScale => InstinctCatalog.PerchRegenScale(Active);

        public static float FocusConeScale => InstinctCatalog.FocusConeScale(Active);

        /// <summary><see cref="Traits.BirdSpotScale"/>, smaller on a perch with Silent Perch.</summary>
        public static float BirdSpotScale(bool perched) =>
            perched ? Traits.BirdSpotScale * InstinctCatalog.PerchDetectScale(Active) : Traits.BirdSpotScale;
    }
}
