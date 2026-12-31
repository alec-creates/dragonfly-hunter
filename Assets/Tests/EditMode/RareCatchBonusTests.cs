using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class RareCatchBonusTests
    {
        [Test]
        public void ARareCatch_CountsOnce()
        {
            bool consumed = false;

            Assert.IsTrue(RareCatchBonus.Claim(ref consumed, true));
            Assert.IsTrue(consumed);
            Assert.IsFalse(RareCatchBonus.Claim(ref consumed, true), "A second call on the same prey does nothing.");
        }

        [Test]
        public void ARareJuvenileCatch_NeverPaysLessThanThePreyItselfOrAnOrdinaryFood()
        {
            float food = JuvenilePacing.StandardFoodGrowth;

            Assert.Greater(RareCatchBonus.JuvenileGrowth(food), food);
            Assert.AreEqual(food * 5f, RareCatchBonus.JuvenileGrowth(food * 5f));
        }

        [Test]
        public void ADeadCatcher_GetsNothing()
        {
            bool consumed = false;

            Assert.IsFalse(RareCatchBonus.Claim(ref consumed, false));
            Assert.IsFalse(RareCatchBonus.Claim(ref consumed, true), "The prey is already spent.");
        }
    }
}
