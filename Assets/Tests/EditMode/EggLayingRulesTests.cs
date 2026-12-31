using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class EggLayingRulesTests
    {
        [Test]
        public void OnlyAFedApexElderLaysEggs()
        {
            Assert.IsFalse(EggLayingRules.CanLay(GrowthStage.YoungAdult, false, 50, 3));
            Assert.IsFalse(EggLayingRules.CanLay(GrowthStage.Prime, false, 50, 3));
            Assert.IsFalse(EggLayingRules.CanLay(GrowthStage.ApexElder, false, 2, 3), "Still hungry.");
            Assert.IsTrue(EggLayingRules.CanLay(GrowthStage.ApexElder, false, 3, 3));
        }

        [Test]
        public void QuickTestLetsAnyAdultLayEggs()
        {
            Assert.IsFalse(EggLayingRules.CanLay(GrowthStage.Nymph, true, 1, 1));
            Assert.IsTrue(EggLayingRules.CanLay(GrowthStage.YoungAdult, true, 1, 1));
        }
    }
}
