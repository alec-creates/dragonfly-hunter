using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class RareCatchBonusTests
    {
        [Test]
        public void TheBonus_IsPaidOnce()
        {
            bool consumed = false;

            Assert.AreEqual(8, RareCatchBonus.Claim(ref consumed, true, 8));
            Assert.IsTrue(consumed);
            Assert.AreEqual(0, RareCatchBonus.Claim(ref consumed, true, 8), "A second call on the same prey pays nothing.");
        }

        [Test]
        public void RarePrey_IsWorthMoreThanAnOrdinaryCatch_ButLessThanAKill()
        {
            GrowthLifecycle plain = Adult(), rare = Adult(), kill = Adult();
            plain.RecordCatch(true);
            rare.RecordCatch(true, true);
            kill.RecordKill();

            Assert.Greater(rare.Points, plain.Points);
            Assert.Less(rare.Points, kill.Points);
        }

        [Test]
        public void ARareJuvenileCatch_NeverPaysLessThanThePreyItselfOrAnOrdinaryFood()
        {
            float food = JuvenilePacing.StandardFoodGrowth;

            Assert.Greater(RareCatchBonus.JuvenileGrowth(food), food);
            Assert.AreEqual(food * 5f, RareCatchBonus.JuvenileGrowth(food * 5f));
        }

        private static GrowthLifecycle Adult()
        {
            var growth = new GrowthLifecycle();
            growth.BecomeAdult();
            return growth;
        }

        [Test]
        public void ADeadCatcher_GetsNothing()
        {
            bool consumed = false;

            Assert.AreEqual(0, RareCatchBonus.Claim(ref consumed, false, 8));
            Assert.AreEqual(0, RareCatchBonus.Claim(ref consumed, true, 8), "The prey is already spent.");
        }

        [Test]
        public void ANegativeBonus_NeverTakesPoints()
        {
            bool consumed = false;

            Assert.AreEqual(0, RareCatchBonus.Claim(ref consumed, true, -5));
        }
    }
}
