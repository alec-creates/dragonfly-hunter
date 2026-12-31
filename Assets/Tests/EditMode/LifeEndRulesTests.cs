using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class LifeEndRulesTests
    {
        [Test]
        public void ALifeUnderWay_CanBeLost()
        {
            Assert.IsTrue(LifeEndRules.CanDie(isDead: false, inArena: false, generationComplete: false));
        }

        [Test]
        public void ADeadBug_DoesNotDieTwice()
        {
            Assert.IsFalse(LifeEndRules.CanDie(isDead: true, inArena: false, generationComplete: false));
            Assert.IsFalse(LifeEndRules.CanDie(isDead: true, inArena: true, generationComplete: false));
        }

        [Test]
        public void EggsLaid_TheFinishedLifeCannotBeLost()
        {
            Assert.IsFalse(LifeEndRules.CanDie(isDead: false, inArena: false, generationComplete: true));
        }

        [Test]
        public void AnArenaBug_DiesWhateverTheMarshLineageWaitsFor()
        {
            Assert.IsTrue(LifeEndRules.CanDie(isDead: false, inArena: true, generationComplete: true));
        }
    }
}
