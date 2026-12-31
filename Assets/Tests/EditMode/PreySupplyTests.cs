using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class PreySupplyTests
    {
        // The shipped fly regrowth: 60 to 120 seconds.
        private const float MeanDelay = 90f;

        [Test]
        public void EveryDragonflyGetsItsNeedWithSlackUpToAFullMarsh()
        {
            for (int dragonflies = 1; dragonflies <= MarshEcosystemConfig.DefaultPlayerCap; dragonflies++)
            {
                float supply = PreySupply.PerMinute(PreySupply.FliesPerArea(dragonflies), MeanDelay)
                    * PreySupply.RegrowRate(dragonflies, MeanDelay);
                Assert.GreaterOrEqual(supply / dragonflies, PreySupply.NeedPerMinute * PreySupply.Slack - 1e-3f, dragonflies + " dragonflies");
            }
        }

        [Test]
        public void TheFlyCountGrowsWithDragonfliesAndStopsAtTheCap()
        {
            Assert.AreEqual(PreySupply.BaseFliesPerArea, PreySupply.FliesPerArea(0), "an empty marsh is stocked for one");
            Assert.AreEqual(PreySupply.BaseFliesPerArea, PreySupply.FliesPerArea(1));
            Assert.Greater(PreySupply.FliesPerArea(2), PreySupply.FliesPerArea(1));
            Assert.AreEqual(PreySupply.MaxFliesPerArea, PreySupply.FliesPerArea(12));
            Assert.AreEqual(PreySupply.MaxFliesPerArea, PreySupply.FliesPerArea(500));
        }

        [Test]
        public void RegrowthIsOnlyEverHurried()
        {
            Assert.AreEqual(1f, PreySupply.RegrowRate(1, 10f), "already quick enough");
            Assert.AreEqual(1f, PreySupply.RegrowRate(1, 0f));
        }
    }
}
