using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class LifeEndRulesTests
    {
        [Test]
        public void ALifeUnderWay_CanBeLost()
        {
            Assert.IsTrue(LifeEndRules.CanDie(isDead: false, inArena: false, generationComplete: false, transitioning: false));
        }

        [Test]
        public void ADeadBug_DoesNotDieTwice()
        {
            Assert.IsFalse(LifeEndRules.CanDie(isDead: true, inArena: false, generationComplete: false, transitioning: false));
            Assert.IsFalse(LifeEndRules.CanDie(isDead: true, inArena: true, generationComplete: false, transitioning: false));
        }

        [Test, Category("Smoke")]
        public void EggsLaid_TheFinishedLifeCannotBeLost()
        {
            Assert.IsFalse(LifeEndRules.CanDie(isDead: false, inArena: false, generationComplete: true, transitioning: false));
        }

        [Test, Category("Smoke")]
        public void AFadeToTheNextLife_CannotBeInterruptedByALateBite()
        {
            Assert.IsFalse(LifeEndRules.CanDie(isDead: false, inArena: false, generationComplete: false, transitioning: true));
        }

        [Test]
        public void AnArenaBug_DiesWhateverTheMarshLineageWaitsFor()
        {
            Assert.IsTrue(LifeEndRules.CanDie(isDead: false, inArena: true, generationComplete: true, transitioning: false));
            Assert.IsTrue(LifeEndRules.CanDie(isDead: false, inArena: true, generationComplete: false, transitioning: true));
        }
    }
}
