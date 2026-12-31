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
            stillSpeed: MantisRules.StillSpeed, visibilityReduction: 0.4f,
            stalkSpeed: 2f, stalkDrainScale: 0.2f, refillDelay: 0.25f);

        public readonly float SecondsToFill;
        public readonly float SecondsToBreak;
        /// <summary>At or below this speed, in m/s, the mantis counts as still.</summary>
        public readonly float StillSpeed;
        /// <summary>
        /// Visibility a full camouflage removes before part effects, 0 to 1. A tuning guess: 0.4 leaves a frozen mantis
        /// at 60% of its spotted range, and Lichen Shell (-20%) and reeds stack on top.
        /// </summary>
        public readonly float VisibilityReduction;
        /// <summary>
        /// Up to this speed, in m/s, a moving mantis is stalking: cover drains at <see cref="StalkDrainScale"/>. A little
        /// above <see cref="MantisMoveTuning.StalkSpeed"/>, so the creep always counts and so does a gently pushed stick.
        /// </summary>
        public readonly float StalkSpeed;
        /// <summary>Share of the normal drain a stalk costs. 0.2 takes 5 s (about 9 m of creeping) to lose a full camouflage.</summary>
        public readonly float StalkDrainScale;
        /// <summary>Seconds a mantis that moved or attacked must rest before cover builds again, so tapping the stick cannot keep it topped up.</summary>
        public readonly float RefillDelay;

        public MantisCamouflageTuning(float secondsToFill, float secondsToBreak, float stillSpeed, float visibilityReduction,
            float stalkSpeed = 2f, float stalkDrainScale = 0.2f, float refillDelay = 0.25f)
        {
            SecondsToFill = MantisMath.AtLeast(secondsToFill, 0.01f);
            SecondsToBreak = MantisMath.AtLeast(secondsToBreak, 0.01f);
            StillSpeed = MantisMath.AtLeast(stillSpeed, 0f);
            VisibilityReduction = MantisMath.Clamp01(visibilityReduction);
            StalkSpeed = MantisMath.AtLeast(stalkSpeed, StillSpeed);
            StalkDrainScale = MantisMath.Clamp01(stalkDrainScale);
            RefillDelay = MantisMath.AtLeast(refillDelay, 0f);
        }

        /// <summary>True for a mantis moving slowly enough to creep. Still, fast and unreadable (NaN) speeds are not stalking.</summary>
        public bool IsStalking(float speed) => speed > StillSpeed && speed <= StalkSpeed;

        /// <summary>
        /// The time step to feed the stillness clock at <paramref name="speed"/>: shortened while stalking so cover drains
        /// slowly, whole otherwise.
        /// </summary>
        public float CoverStep(float deltaTime, float speed) => IsStalking(speed) ? deltaTime * StalkDrainScale : deltaTime;
    }
}
