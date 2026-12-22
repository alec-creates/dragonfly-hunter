namespace DragonflyHunter.Core
{
    /// <summary>
    /// A one-shot moment <see cref="RunState.Feedback"/> can raise.
    /// Sustained danger is <see cref="RunState.ThreatIntensity"/>, not one of these.
    /// </summary>
    public enum ThreatBeat
    {
        PredatorLock,
        PredatorDive,
        ShieldAbsorb,
        JawStrike,
        PreyCatch,
        FlyCatch,
        HuskBurst,
        ReedAmbush,
        ClutchHeat,
        GeneDiscovered,
        RareCatch,
        /// <summary>A mantis killed a perched dragonfly with one latch. Raised for both players.</summary>
        PerchAmbush
    }
}
