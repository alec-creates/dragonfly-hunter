namespace DragonflyHunter.Core
{
    /// <summary>
    /// When a dragonfly may lay its eggs. Eggs end the life and count for the bloodline, so they are an Apex Elder's
    /// reward: a younger adult that laid them would lose its life for nothing.
    /// </summary>
    public static class EggLayingRules
    {
        /// <summary>Old enough to be told about the better pond. Quick Test Mode only asks for an adult.</summary>
        public static bool IsGrown(GrowthStage stage, bool quickTest) =>
            quickTest ? stage != GrowthStage.Nymph : stage == GrowthStage.ApexElder;

        public static bool CanLay(GrowthStage stage, bool quickTest, int fliesEaten, int fliesNeeded) =>
            IsGrown(stage, quickTest) && fliesEaten >= fliesNeeded;
    }
}
