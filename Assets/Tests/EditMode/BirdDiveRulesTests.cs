using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class BirdDiveRulesTests
    {
        private const float CatchRadius = 1.1f;

        [Test]
        public void ADiveReachesPreyOnALilyPadButNotTheWater()
        {
            const float water = -0.95f;
            const float pad = -0.9f;
            float floor = BirdDiveRules.Floor(pad, water);
            Assert.Less(floor, pad + CatchRadius * 0.5f, "Low enough to catch it.");
            Assert.Greater(floor, water);
        }

        [Test]
        public void ADiveNeverEntersTheGroundAndLeavesHighPreyAtTheUsualHeight()
        {
            Assert.Greater(BirdDiveRules.Floor(-0.9f, 0.5f), 0.5f, "A bank higher than the prey.");
            Assert.AreEqual(BirdDiveRules.UsualFloor, BirdDiveRules.Floor(4f, 0f));
        }
    }
}
