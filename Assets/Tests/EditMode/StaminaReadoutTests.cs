using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class StaminaReadoutTests
    {
        [Test]
        public void InFlightItCountsDownTheStrikes()
        {
            var stamina = new FlightStamina();
            Assert.AreEqual(2, stamina.InterceptsLeft);
            Assert.AreEqual(StaminaMood.Fresh, StaminaReadout.Mood(stamina, false));
            stamina.TrySpendIntercept();
            Assert.AreEqual(1, stamina.InterceptsLeft);
            Assert.AreEqual(StaminaMood.LastStrike, StaminaReadout.Mood(stamina, false));
            stamina.TrySpendIntercept();
            Assert.AreEqual(0, stamina.InterceptsLeft);
            Assert.AreEqual(StaminaMood.Spent, StaminaReadout.Mood(stamina, false));
        }

        [Test]
        public void TheWarningAgreesWithWhatAStrikeCosts()
        {
            var stamina = new FlightStamina(interceptCost: 0.25f);
            for (int left = 4; left > 0; left--)
            {
                Assert.AreEqual(left, stamina.InterceptsLeft);
                Assert.IsTrue(stamina.TrySpendIntercept());
            }
            Assert.IsFalse(stamina.CanAffordIntercept);
            Assert.AreEqual(StaminaMood.Spent, StaminaReadout.Mood(stamina, false));
        }

        [Test]
        public void OnAPerchItSaysWhenToLeave()
        {
            var stamina = new FlightStamina();
            stamina.TrySpendIntercept();
            stamina.TrySpendIntercept();
            Assert.AreEqual(StaminaMood.Resting, StaminaReadout.Mood(stamina, true));
            stamina.Tick(10f, true);
            Assert.AreEqual(StaminaMood.Rested, StaminaReadout.Mood(stamina, true));
        }

        [Test]
        public void RecoveryStartsOnlyAfterTheDelay()
        {
            var stamina = new FlightStamina();
            Assert.IsFalse(stamina.IsRecovering, "nothing to recover");
            stamina.TrySpendIntercept();
            Assert.IsFalse(stamina.IsRecovering);
            stamina.Tick(FlightStamina.DefaultRegenDelay + 0.1f, false);
            Assert.IsTrue(stamina.IsRecovering);
        }

        [Test]
        public void OnlyAFreshHunterIsLeftInPeace()
        {
            Assert.AreEqual("", StaminaReadout.Line(StaminaMood.Fresh));
            foreach (StaminaMood mood in new[] { StaminaMood.LastStrike, StaminaMood.Spent, StaminaMood.Resting, StaminaMood.Rested })
                Assert.IsNotEmpty(StaminaReadout.Line(mood));
        }
    }
}
