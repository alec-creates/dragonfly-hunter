namespace DragonflyHunter.Core
{
    /// <summary>
    /// When a bug may lay its eggs: a dragonfly at the better pond, a mantis on the reed in the apex territory. Eggs end
    /// the life and count for the bloodline, so they are an Apex Elder's reward: a younger adult that laid them would lose
    /// its life for nothing.
    /// </summary>
    public static class EggLayingRules
    {
        /// <summary>Old enough to be told about the better pond. Quick Test Mode only asks for an adult.</summary>
        public static bool IsGrown(GrowthStage stage, bool quickTest) =>
            quickTest ? stage != GrowthStage.Nymph : stage == GrowthStage.ApexElder;

        public static bool CanLay(GrowthStage stage, bool quickTest, int fliesEaten, int fliesNeeded) =>
            IsGrown(stage, quickTest) && fliesEaten >= fliesNeeded;

        /// <summary>
        /// A mantis has to hold the territory (<see cref="ApexTerritory.IsCrowned"/>). Quick Test Mode skips the crown, which
        /// only an Apex Elder can win.
        /// </summary>
        public static bool CanLayOotheca(GrowthStage stage, bool quickTest, bool crowned) =>
            IsGrown(stage, quickTest) && (crowned || quickTest);
    }
}
