namespace DragonflyHunter.Core
{
    /// <summary>
    /// How a still mantis disappears. The fill and drain times and the still speed reuse <see cref="MantisRules"/>, so a
    /// player mantis and an NPC mantis driven by <see cref="MantisAmbushTracker"/> ambush on the same clock.
    /// </summary>
    public readonly struct MantisCamouflageTuning
    {
        public static readonly MantisCamouflageTuning Default = new MantisCamouflageTuning(
            secondsToFill: MantisRules.SecondsToFullCharge, secondsToBreak: MantisRules.SecondsToBreakCover,
            stillSpeed: MantisRules.StillSpeed, visibilityReduction: 0.4f);

        public readonly float SecondsToFill;
        public readonly float SecondsToBreak;
        /// <summary>At or below this speed, in m/s, the mantis counts as still.</summary>
        public readonly float StillSpeed;
        /// <summary>
        /// Visibility a full camouflage removes before part effects, 0 to 1. A tuning guess: 0.4 leaves a frozen mantis
        /// at 60% of its spotted range, and Lichen Shell (-20%) and reeds stack on top.
        /// </summary>
        public readonly float VisibilityReduction;

        public MantisCamouflageTuning(float secondsToFill, float secondsToBreak, float stillSpeed, float visibilityReduction)
        {
            SecondsToFill = MantisMath.AtLeast(secondsToFill, 0.01f);
            SecondsToBreak = MantisMath.AtLeast(secondsToBreak, 0.01f);
            StillSpeed = MantisMath.AtLeast(stillSpeed, 0f);
            VisibilityReduction = MantisMath.Clamp01(visibilityReduction);
        }
    }
}
