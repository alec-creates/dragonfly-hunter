using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class WeatherRunClockTests
    {
        [Test]
        public void ReadsZeroUntilAnchored()
        {
            var clock = new WeatherRunClock();
            Assert.IsFalse(clock.HasOrigin);
            Assert.AreEqual(0d, clock.RunSeconds(500d));
        }

        [Test]
        public void HostAndClientSharingAnOriginReadTheSameRunTime()
        {
            var host = new WeatherRunClock();
            host.Rebase(1000d, 42d);
            var client = new WeatherRunClock();
            client.SetOrigin(host.Origin);
            Assert.AreEqual(host.RunSeconds(1010d), client.RunSeconds(1010d));
            Assert.AreEqual(52d, client.RunSeconds(1010d), 1e-9);
        }

        [Test]
        public void RebasingOntoANewClockCarriesOnWithoutAJump()
        {
            var clock = new WeatherRunClock();
            clock.Rebase(20d, 0d);
            double before = clock.RunSeconds(95d);
            // Hosting starts: the server clock reads 3 while the local one read 95.
            clock.Rebase(3d, before);
            Assert.AreEqual(before, clock.RunSeconds(3d), 1e-9);
            Assert.AreEqual(before + 5d, clock.RunSeconds(8d), 1e-9);
        }

        [Test]
        public void NeverNegativeAndNeverPastTheSchedule()
        {
            var clock = new WeatherRunClock();
            clock.SetOrigin(100d);
            Assert.AreEqual(0d, clock.RunSeconds(50d));
            Assert.AreEqual(WeatherSchedule.MaxTime, clock.RunSeconds(100d + WeatherSchedule.MaxTime * 2d));
            clock.Clear();
            Assert.IsFalse(clock.HasOrigin);
        }
    }
}
