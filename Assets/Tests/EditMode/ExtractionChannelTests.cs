using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class ExtractionChannelTests
    {
        private static int TickFor(ExtractionChannel channel, float seconds, bool inside = true, bool canChannel = true)
        {
            int completions = 0;
            for (float t = 0f; t < seconds - 1e-4f; t += 0.1f)
                if (channel.Tick(0.1f, inside, canChannel)) completions++;
            return completions;
        }

        [Test]
        public void HoldingTheZoneForFiveSecondsExtractsOnce()
        {
            var channel = new ExtractionChannel();
            Assert.AreEqual(5f, channel.Seconds);
            Assert.AreEqual(0, TickFor(channel, 4.5f));
            Assert.IsTrue(channel.IsChanneling);
            Assert.AreEqual(0.9f, channel.Progress, 0.02f);
            Assert.AreEqual(1, TickFor(channel, 1f));
            Assert.IsTrue(channel.IsComplete);
            Assert.AreEqual(0, TickFor(channel, 2f), "completes exactly once");
        }

        [Test]
        public void LeavingTheZoneStartsOver()
        {
            var channel = new ExtractionChannel();
            TickFor(channel, 4f);
            channel.Tick(0.1f, false, true);
            Assert.AreEqual(0f, channel.Progress);
            Assert.AreEqual(0, TickFor(channel, 4f));
            Assert.IsFalse(channel.IsComplete);
        }

        [Test]
        public void DamageInterruptsTheChannel()
        {
            var channel = new ExtractionChannel();
            TickFor(channel, 3f);
            channel.NotifyDamaged();
            Assert.AreEqual(0f, channel.Progress);
            Assert.AreEqual(1, channel.Interruptions);
            Assert.AreEqual(0, TickFor(channel, 4f));
            Assert.AreEqual(1, TickFor(channel, 1.1f));
        }

        [Test]
        public void DamageOutsideAChannelCountsForNothing()
        {
            var channel = new ExtractionChannel();
            channel.NotifyDamaged();
            Assert.AreEqual(0, channel.Interruptions);
        }

        [Test]
        public void DeadOrPausedBugsCannotChannel()
        {
            var channel = new ExtractionChannel();
            Assert.AreEqual(0, TickFor(channel, 6f, true, false));
            Assert.AreEqual(0f, channel.Progress);
        }

        [Test]
        public void ResetAllowsANewExtraction()
        {
            var channel = new ExtractionChannel(1f);
            TickFor(channel, 1.1f);
            Assert.IsTrue(channel.IsComplete);
            channel.Reset();
            Assert.IsFalse(channel.IsComplete);
            Assert.AreEqual(1, TickFor(channel, 1.1f));
        }
    }
}
