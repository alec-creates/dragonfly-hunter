using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    /// <summary>Who is seen to take a fly when nobody said who did.</summary>
    public class CatcherGuessTests
    {
        [Test]
        public void TheClosestLegsWinWhateverTheOrder()
        {
            Vector3 near = Vector3.back;
            Vector3 far = Vector3.back * 2.5f;

            var guess = new CatcherGuess(Vector3.zero);
            Assert.IsTrue(guess.Offer(far, Vector3.forward, 0f));
            Assert.IsTrue(guess.Offer(near, Vector3.forward, 0f), "A closer one takes over.");

            guess = new CatcherGuess(Vector3.zero);
            Assert.IsTrue(guess.Offer(near, Vector3.forward, 0f));
            Assert.IsFalse(guess.Offer(far, Vector3.forward, 0f));
            Assert.IsFalse(guess.Offer(near, Vector3.forward, 0f), "A tie keeps the first.");
        }

        [Test]
        public void NobodyInReachMeansNobodyCaughtIt()
        {
            var guess = new CatcherGuess(Vector3.zero);
            Assert.IsFalse(guess.Offer(Vector3.back * 20f, Vector3.forward, 0f));
        }
    }
}
