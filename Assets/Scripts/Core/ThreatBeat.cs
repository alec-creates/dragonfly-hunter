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
        RareCatch,
        /// <summary>A mantis killed this perched dragonfly with one latch. The mantis gets <see cref="BugKill"/>.</summary>
        PerchAmbush,
        /// <summary>The local player killed and ate another bug.</summary>
        BugKill
    }
}
