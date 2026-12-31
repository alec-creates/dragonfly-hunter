using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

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
        public void AMantisThatFreezesAtTheWarningIsHiddenBeforeANightDiveLands()
        {
            // Birds as shipped (BirdPacing.asset, Bird.prefab): a 1.8 s warning, then a dive at 19 m/s from a circle 14 m out
            // and 18 m up, caught at 1.1 m. Night shortens both.
            const float night = NightThreatRules.LoopNightLevel;
            float warning = 1.8f * NightThreatRules.WarningSecondsScale(night);
            float dive = (Mathf.Sqrt(14f * 14f + 18f * 18f) - 1.1f) / (19f * NightThreatRules.DiveSpeedScale(night));

            var camouflage = new MantisCamouflage(MantisCamouflageTuning.Default, null);
            camouflage.Tick(0.01f, 5f, false, false);
            float frozen = 0f;
            while (BirdMantisRules.IsExposed(camouflage.Level, false) && frozen < 10f)
            {
                camouflage.Tick(0.01f, 0f, false, false);
                frozen += 0.01f;
            }
            Assert.Less(frozen, warning + dive);
        }
    }
}
