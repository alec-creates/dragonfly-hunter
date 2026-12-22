using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class PerchRulesTests
    {
        private static bool Hang(PerchRules rules, float seconds) => rules.Tick(seconds, true, 0.5f, 0.2f, false);

        [Test]
        public void SettlesAfterTheSettleTime()
        {
            var rules = new PerchRules();
            Assert.IsFalse(Hang(rules, 0.3f));
            Assert.IsTrue(Hang(rules, 0.2f));
            Assert.IsTrue(rules.IsPerched);
        }

        [Test]
        public void NeverSettlesHighFastOverNothingOrWhileSteering()
        {
            var rules = new PerchRules();
            Assert.IsFalse(rules.Tick(1f, false, 0f, 0f, false));
            Assert.IsFalse(rules.Tick(1f, true, 2f, 0f, false));
            Assert.IsFalse(rules.Tick(1f, true, -0.1f, 0f, false));
            Assert.IsFalse(rules.Tick(1f, true, 0.5f, 3f, false));
            Assert.IsFalse(rules.Tick(1f, true, 0.5f, 0f, true));
        }

        [Test]
        public void AnInterruptionRestartsTheSettle()
        {
            var rules = new PerchRules();
            Hang(rules, 0.3f);
            rules.Tick(0.02f, true, 0.5f, 3f, false);
            Assert.IsFalse(Hang(rules, 0.3f));
            Assert.IsTrue(Hang(rules, 0.2f));
        }

        [Test]
        public void StaysPerchedUntilItWantsToFly()
        {
            var rules = new PerchRules();
            Hang(rules, 1f);
            Assert.IsTrue(rules.Tick(0.02f, true, 5f, 9f, false));
            Assert.IsFalse(rules.Tick(0.02f, true, 0.5f, 0f, true));
        }

        [Test]
        public void TakeOffClearsThePerchAndTheSettleTime()
        {
            var rules = new PerchRules();
            Hang(rules, 1f);
            rules.TakeOff();
            Assert.IsFalse(rules.IsPerched);
            Assert.IsFalse(Hang(rules, 0.3f));
        }

        [Test]
        public void BadTicksAreIgnored()
        {
            var rules = new PerchRules();
            Assert.IsFalse(Hang(rules, float.PositiveInfinity));
            Assert.IsFalse(Hang(rules, float.NaN));
            Assert.IsFalse(Hang(rules, -1f));
        }
    }
}
