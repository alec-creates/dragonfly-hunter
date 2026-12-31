using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class SharedStageWaitTests
    {
        [Test]
        public void ABodyWaitsForItsStage_AndTakingItBackHidesNothing()
        {
            var wait = new SharedStageWait();
            wait.Hear(SharedLook.NotSent);
            Assert.IsTrue(wait.IsWaiting);

            wait.Hear(SharedLook.Prime);
            Assert.IsFalse(wait.IsWaiting);
            wait.Hear(SharedLook.NotSent);
            Assert.IsFalse(wait.IsWaiting);
            Assert.AreEqual(GrowthStage.Prime, wait.Stage);
        }

        [Test]
        public void AnOwnerThatNeverSendsAStageCannotStayInvisible()
        {
            var wait = new SharedStageWait();
            wait.Tick(5f);
            Assert.IsTrue(wait.IsWaiting, "a loading stall on the spawn frame does not use up the wait");
            wait.Hear(SharedLook.NotSent);
            for (float t = 0f; t < SharedStageWait.MaxSeconds; t += 0.02f) wait.Tick(0.02f);
            Assert.IsFalse(wait.IsWaiting, "repeating 'not sent' does not start the wait again");
            Assert.AreEqual(GrowthStage.YoungAdult, wait.Stage);
        }
    }
}
