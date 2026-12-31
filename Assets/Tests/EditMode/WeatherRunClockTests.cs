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
        public void TheMarshsTimeCarriesOnThroughHostingAFailedJoinAndLeaving()
        {
            var clock = new WeatherRunClock();
            clock.Rebase(20d, 0d);
            double run = clock.Advance(0d, 320d, 0.1d);
            Assert.AreEqual(300d, run, 1e-9);

            // Hosting: the server clock starts over.
            clock.Rebase(0d, run);
            run = clock.Advance(run, 10d, 0.1d);
            Assert.AreEqual(310d, run, 1e-9);
            // Closing the marsh: back on the local clock.
            clock.Rebase(330d, run);
            run = clock.Advance(run, 340d, 0.1d);
            Assert.AreEqual(320d, run, 1e-9);

            // Joining: no answer from the host yet, and the join fails.
            clock.Clear();
            run = clock.Advance(run, 0d, 0.5d);
            Assert.AreEqual(320.5d, run, 1e-9);
            clock.Rebase(340.5d, run);
            run = clock.Advance(run, 341.5d, 0.1d);
            Assert.AreEqual(321.5d, run, 1e-9);

            // Joining again: the host answers, its time holds, and leaving carries on from it.
            clock.Clear();
            clock.SetOrigin(-1000d);
            run = clock.Advance(run, 50d, 0.1d);
            Assert.AreEqual(1050d, run, 1e-9);
            clock.Rebase(400d, run);
            Assert.AreEqual(1051d, clock.Advance(run, 401d, 0.1d), 1e-9);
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
