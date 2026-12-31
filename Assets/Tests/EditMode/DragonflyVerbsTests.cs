using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    /// <summary>When a dragonfly's body starts and ends each act.</summary>
    public class DragonflyVerbsTests
    {
        private const float Frame = 1f / 60f;

        [Test]
        public void LandingFlaresThenRestsAndLeavingBurstsBackIntoPlainFlight()
        {
            var verbs = new DragonflyVerbs();
            Fly(verbs, false, 0.5f);
            Fly(verbs, true, 0.2f);
            Assert.Greater(verbs.Flare, verbs.Rest, "It brakes before it sits.");
            Fly(verbs, true, 2f);
            Assert.AreEqual(1f, verbs.Rest);
            Assert.AreEqual(0f, verbs.Flare);
            Fly(verbs, false, 0.15f);
            Assert.AreEqual(1f, verbs.TakeOff);
            Fly(verbs, false, 1f);
            Assert.AreEqual(0f, verbs.TakeOff + verbs.Rest + verbs.Flare);
        }

        private static void Fly(DragonflyVerbs verbs, bool perched, float seconds)
        {
            for (float t = 0f; t < seconds; t += Frame) verbs.Step(false, false, perched, false, 0f, Frame);
        }
    }
}
