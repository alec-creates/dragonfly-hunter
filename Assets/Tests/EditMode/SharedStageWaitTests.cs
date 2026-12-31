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
            wait.Tick(SharedStageWait.MaxSeconds * 0.5f);
            Assert.IsTrue(wait.IsWaiting);
            wait.Hear(SharedLook.NotSent);
            wait.Tick(SharedStageWait.MaxSeconds * 0.5f);
            Assert.IsFalse(wait.IsWaiting, "repeating 'not sent' does not start the wait again");
            Assert.AreEqual(GrowthStage.YoungAdult, wait.Stage);
        }
    }
}
