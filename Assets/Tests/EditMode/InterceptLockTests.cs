using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class InterceptLockTests
    {
        [Test, Category("Smoke")]
        public void ReadyMeansReachStaminaAndAFreeBody()
        {
            Assert.AreEqual(InterceptVerdict.Ready, InterceptLock.Judge(true, true, true));
            Assert.AreEqual(InterceptVerdict.OutOfReach, InterceptLock.Judge(false, true, true));
            Assert.AreEqual(InterceptVerdict.NoStamina, InterceptLock.Judge(true, false, true));
            Assert.AreEqual(InterceptVerdict.NoStamina, InterceptLock.Judge(false, false, false));
            Assert.AreEqual(InterceptVerdict.OutOfReach, InterceptLock.Judge(false, true, false));
            Assert.AreEqual(InterceptVerdict.Busy, InterceptLock.Judge(true, true, false));
        }

        [Test]
        public void TheMarkerGrowsWithDistanceButNeverVanishesUpClose()
        {
            Assert.AreEqual(InterceptLock.MinMarkerSize, InterceptLock.MarkerSize(InterceptVerdict.Ready, 0f, 0f), 1e-4f);
            Assert.AreEqual(0.5f, InterceptLock.MarkerSize(InterceptVerdict.Ready, 20f, 0f), 1e-4f);
        }

        [Test]
        public void OnlyAStrikeThatWouldFlyBeats()
        {
            const float quarterBeat = 1f / 12f;
            Assert.Greater(InterceptLock.MarkerSize(InterceptVerdict.Ready, 20f, quarterBeat),
                           InterceptLock.MarkerSize(InterceptVerdict.Ready, 20f, 0f));
            foreach (InterceptVerdict verdict in new[] { InterceptVerdict.OutOfReach, InterceptVerdict.NoStamina, InterceptVerdict.Busy })
                Assert.AreEqual(InterceptLock.MarkerSize(verdict, 20f, 0f), InterceptLock.MarkerSize(verdict, 20f, quarterBeat));
        }

        [Test]
        public void ReadyReachAndTiredDifferInSize()
        {
            float ready = InterceptLock.MarkerSize(InterceptVerdict.Ready, 20f, 0f);
            float tired = InterceptLock.MarkerSize(InterceptVerdict.NoStamina, 20f, 0f);
            Assert.Less(tired, ready);
            Assert.Less(InterceptLock.MarkerSize(InterceptVerdict.OutOfReach, 20f, 0f), tired);
        }

        [Test]
        public void BusyIsLargerThanTheReadyBeatEverGets()
        {
            const float quarterBeat = 1f / 12f;
            float readyPeak = InterceptLock.MarkerSize(InterceptVerdict.Ready, 20f, quarterBeat);
            Assert.Greater(InterceptLock.MarkerSize(InterceptVerdict.Busy, 20f, 0f), readyPeak * 1.1f);
        }
    }
}
