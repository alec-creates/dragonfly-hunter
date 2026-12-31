using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class FlightStaminaTests
    {
        [Test]
        public void StartsFullAndPaysForInterceptsAndDarts()
        {
            var stamina = new FlightStamina();
            Assert.AreEqual(1f, stamina.Level);
            Assert.IsTrue(stamina.TrySpendIntercept());
            Assert.AreEqual(0.65f, stamina.Level, 1e-4f);
            stamina.SpendDart();
            Assert.AreEqual(0.53f, stamina.Level, 1e-4f);
        }

        [Test, Category("Smoke")]
        public void ARefusedInterceptSpendsNothing()
        {
            var stamina = new FlightStamina();
            stamina.TrySpendIntercept();
            stamina.TrySpendIntercept();
            Assert.IsFalse(stamina.CanAffordIntercept);
            Assert.IsFalse(stamina.TrySpendIntercept());
            Assert.AreEqual(0.3f, stamina.Level, 1e-4f);
        }

        [Test]
        public void ADartTakesWhatIsThereAndStopsAtZero()
        {
            var stamina = new FlightStamina();
            for (int i = 0; i < 12; i++) stamina.SpendDart();
            Assert.AreEqual(0f, stamina.Level);
        }

        [Test]
        public void RegenWaitsOutTheDelayAndKeepsOnlyTheLeftover()
        {
            var stamina = new FlightStamina();
            stamina.TrySpendIntercept();
            stamina.Tick(0.5f, false);
            Assert.AreEqual(0.65f, stamina.Level, 1e-4f);
            stamina.Tick(1.3f, false); // 0.3 s of delay left, then 1 s of regen
            Assert.AreEqual(0.71f, stamina.Level, 1e-4f);
        }

        [Test, Category("Smoke")]
        public void APerchRestoresFarFasterThanTheAir()
        {
            var air = new FlightStamina();
            var perch = new FlightStamina();
            air.TrySpendIntercept();
            perch.TrySpendIntercept();
            air.Tick(FlightStamina.DefaultRegenDelay, false);
            perch.Tick(FlightStamina.DefaultRegenDelay, true);
            air.Tick(0.5f, false);
            perch.Tick(0.5f, true);
            Assert.AreEqual(0.68f, air.Level, 1e-4f);
            Assert.AreEqual(0.9f, perch.Level, 1e-4f);
        }

        [Test]
        public void NeverPastFullAndRefillIsImmediate()
        {
            var stamina = new FlightStamina();
            stamina.Tick(100f, true);
            Assert.AreEqual(1f, stamina.Level);
            stamina.TrySpendIntercept();
            stamina.Refill();
            Assert.AreEqual(1f, stamina.Level);
        }

        [Test]
        public void BadTicksAreIgnored()
        {
            var stamina = new FlightStamina(regenDelay: 0f);
            stamina.TrySpendIntercept();
            stamina.Tick(-1f, true);
            stamina.Tick(0f, true);
            stamina.Tick(float.NaN, true);
            stamina.Tick(float.PositiveInfinity, true);
            Assert.AreEqual(0.65f, stamina.Level, 1e-4f);
        }
    }
}
