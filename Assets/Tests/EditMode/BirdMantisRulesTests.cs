using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class BirdMantisRulesTests
    {
        [TearDown]
        public void RestoreTheSwitch() => BirdMantisRules.Enabled = true;

        [Test]
        public void OnlyAMantisInTheOpenIsHunted()
        {
            Assert.IsTrue(BirdMantisRules.IsExposed(0f, false), "Walking in the open.");
            Assert.IsFalse(BirdMantisRules.IsExposed(1f, false), "Camouflaged.");
            Assert.IsFalse(BirdMantisRules.IsExposed(0f, true), "Among reeds.");
            BirdMantisRules.Enabled = false;
            Assert.IsFalse(BirdMantisRules.IsExposed(0f, false));
        }

        [Test]
        public void AFreezingMantisIsHiddenBeforeTheDiveLands()
        {
            var camouflage = new MantisCamouflage(MantisCamouflageTuning.Default, null);
            float seconds = 0f;
            while (BirdMantisRules.IsExposed(camouflage.Level, false) && seconds < 10f)
            {
                camouflage.Tick(0.05f, 0f, false, false);
                seconds += 0.05f;
            }
            Assert.Less(seconds, 2f);
        }
    }
}
