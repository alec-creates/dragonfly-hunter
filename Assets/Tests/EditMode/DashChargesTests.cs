using System;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class DashChargesTests
    {
        [Test]
        public void DoubleDashStartsFullAndEmptiesAfterTwoDashes()
        {
            var dash = new DashCharges(2, 3f);
            Assert.AreEqual(2, dash.Charges);
            Assert.IsTrue(dash.IsFull);
            Assert.AreEqual(0f, dash.Progress);

            Assert.IsTrue(dash.TryUse());
            Assert.IsTrue(dash.TryUse());
            Assert.AreEqual(0, dash.Charges);
            Assert.IsFalse(dash.CanUse);
            Assert.IsFalse(dash.TryUse());
            Assert.AreEqual(0, dash.Charges);
        }

        [Test]
        public void ChargesComeBackOneAtATime()
        {
            var dash = new DashCharges(2, 3f);
            dash.TryUse();
            dash.TryUse();

            dash.Tick(1.5f);
            Assert.AreEqual(0, dash.Charges);
            Assert.AreEqual(0.5f, dash.Progress, 1e-4f);
            Assert.AreEqual(1.5f, dash.SecondsToNext, 1e-4f);

            dash.Tick(1.5f);
            Assert.AreEqual(1, dash.Charges, "First charge back after one recharge time.");
            Assert.AreEqual(0f, dash.Progress, 1e-4f);

            dash.Tick(2.9f);
            Assert.AreEqual(1, dash.Charges, "Second charge needs its own full recharge time.");
            dash.Tick(0.1f);
            Assert.AreEqual(2, dash.Charges);
            Assert.IsTrue(dash.IsFull);
        }

        [Test]
        public void SpendingAChargeKeepsTheOneAlreadyRecharging()
        {
            var dash = new DashCharges(2, 3f);
            dash.TryUse();          // dash in
            dash.Tick(1f);
            Assert.AreEqual(1, dash.Charges);
            Assert.IsTrue(dash.TryUse()); // dash out
            Assert.AreEqual(0, dash.Charges);
            Assert.AreEqual(1f / 3f, dash.Progress, 1e-4f, "The charge on its way back keeps its progress.");

            dash.Tick(2f);
            Assert.AreEqual(1, dash.Charges);
        }

        [Test]
        public void LeftoverTimeCarriesButNeverPastFull()
        {
            var dash = new DashCharges(2, 3f);
            dash.TryUse();
            dash.TryUse();
            dash.Tick(4f);
            Assert.AreEqual(1, dash.Charges);
            Assert.AreEqual(1f / 3f, dash.Progress, 1e-4f);

            dash.Tick(100f);
            Assert.AreEqual(2, dash.Charges);
            Assert.AreEqual(0f, dash.Progress);
            Assert.AreEqual(0f, dash.SecondsToNext);
        }

        [Test]
        public void FullChargesDoNotBankRechargeTime()
        {
            var dash = new DashCharges(1, 6f);
            dash.Tick(10f);
            Assert.IsTrue(dash.TryUse());
            Assert.AreEqual(0f, dash.Progress, "Time spent full does not count toward the next charge.");
            dash.Tick(5.9f);
            Assert.IsFalse(dash.CanUse);
            dash.Tick(0.1f);
            Assert.IsTrue(dash.CanUse);
        }

        [Test]
        public void MothSingleDashWaitsTheLongerRecharge()
        {
            var moth = new DashCharges(1, 6f);
            Assert.IsTrue(moth.TryUse());
            Assert.IsFalse(moth.TryUse());
            moth.Tick(3f);
            Assert.IsFalse(moth.TryUse());
            moth.Tick(3f);
            Assert.IsTrue(moth.TryUse());
        }

        [Test]
        public void GraceAcceptsAChargeAlmostBack()
        {
            var host = new DashCharges(1, 3f);
            host.TryUse();
            host.Tick(2.8f);
            Assert.IsFalse(host.TryUse(), "No grace: not back yet.");
            Assert.IsFalse(host.TryUse(0.1f), "0.2 s short is outside a 0.1 s grace.");
            Assert.IsTrue(host.TryUse(0.3f));
            Assert.AreEqual(0, host.Charges);
            Assert.AreEqual(0f, host.Progress, "The nearly-back charge was the one spent.");

            host.Tick(0.5f);
            Assert.IsFalse(host.TryUse(0.3f), "Grace never reaches a charge that is far from back.");
        }

        [Test]
        public void SetStateAdoptsTheHostsCopyAndClamps()
        {
            var owner = new DashCharges(2, 3f);
            owner.SetState(1, 0.25f);
            Assert.AreEqual(1, owner.Charges);
            Assert.AreEqual(0.25f, owner.Progress, 1e-4f);

            owner.SetState(5, 0.5f);
            Assert.AreEqual(2, owner.Charges);
            Assert.AreEqual(0f, owner.Progress, "Full has nothing recharging.");

            owner.SetState(-1, 2f);
            Assert.AreEqual(0, owner.Charges);
            Assert.AreEqual(1f, owner.Progress, 1e-4f);
        }

        [Test]
        public void ConfigureKeepsProgressShareAndDropsExtraCharges()
        {
            var dash = new DashCharges(2, 3f);
            dash.TryUse();
            dash.Tick(1.5f);
            dash.Configure(2, 6f); // a part that slows the recharge
            Assert.AreEqual(0.5f, dash.Progress, 1e-4f);
            Assert.AreEqual(3f, dash.SecondsToNext, 1e-4f);

            dash.Refill();
            dash.Configure(1, 6f);
            Assert.AreEqual(1, dash.Charges);
            Assert.IsTrue(dash.IsFull);
        }

        [Test]
        public void RefillReadiesEveryCharge()
        {
            var dash = new DashCharges(2, 3f);
            dash.TryUse();
            dash.TryUse();
            dash.Tick(1f);
            dash.Refill();
            Assert.AreEqual(2, dash.Charges);
            Assert.AreEqual(0f, dash.Progress);
        }

        [Test]
        public void BadTuningThrowsAndBadTicksAreIgnored()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new DashCharges(0, 3f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new DashCharges(2, -1f));
            Assert.Throws<ArgumentOutOfRangeException>(() => new DashCharges(2, float.NaN));

            var dash = new DashCharges(2, 3f);
            dash.TryUse();
            dash.Tick(-5f);
            dash.Tick(float.NaN);
            dash.Tick(float.PositiveInfinity);
            Assert.AreEqual(1, dash.Charges);
            Assert.AreEqual(0f, dash.Progress);
        }

        [Test]
        public void ZeroRechargeRefillsOnTheNextTick()
        {
            var dash = new DashCharges(2, 0f);
            dash.TryUse();
            dash.TryUse();
            dash.Tick(0.01f);
            Assert.AreEqual(2, dash.Charges);
        }
    }
}
