using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class GrowthLifecycleTests
    {
        private static GrowthLifecycle Adult()
        {
            var growth = new GrowthLifecycle();
            growth.BecomeAdult();
            return growth;
        }

        [Test]
        public void AJuvenileStartsAsANymphAndEarnsNothing()
        {
            var growth = new GrowthLifecycle();
            growth.RecordKill();
            growth.RecordCatch(true);
            growth.Survive(1000f);
            Assert.AreEqual(GrowthStage.Nymph, growth.Stage);
            Assert.AreEqual(0f, growth.Points);
            Assert.AreEqual(0f, growth.Progress);
        }

        [Test]
        public void TheMoltStartsAYoungAdult()
        {
            GrowthLifecycle growth = Adult();
            Assert.AreEqual(GrowthStage.YoungAdult, growth.Stage);
            Assert.AreEqual(0f, growth.Progress);
        }

        [Test]
        public void StagesTurnExactlyAtTheirThresholds()
        {
            GrowthLifecycle growth = Adult();
            float secondsToPrime = GrowthLifecycle.PrimePoints / GrowthLifecycle.SurvivalPointsPerSecond;
            growth.Survive(secondsToPrime - 1f);
            Assert.AreEqual(GrowthStage.YoungAdult, growth.Stage);
            growth.Survive(1f);
            Assert.AreEqual(GrowthStage.Prime, growth.Stage);
            Assert.AreEqual(0f, growth.Progress, 1e-4f);

            float secondsToElder = (GrowthLifecycle.ApexElderPoints - GrowthLifecycle.PrimePoints) / GrowthLifecycle.SurvivalPointsPerSecond;
            growth.Survive(secondsToElder * 0.5f);
            Assert.AreEqual(GrowthStage.Prime, growth.Stage);
            Assert.AreEqual(0.5f, growth.Progress, 1e-4f);
            growth.Survive(secondsToElder * 0.5f);
            Assert.AreEqual(GrowthStage.ApexElder, growth.Stage);
            Assert.AreEqual(1f, growth.Progress);
        }

        [Test]
        public void InterceptsAndKillsAreWorthMoreThanAPlainCatch()
        {
            GrowthLifecycle plain = Adult(), intercept = Adult(), kill = Adult();
            plain.RecordCatch(false);
            intercept.RecordCatch(true);
            kill.RecordKill();
            Assert.AreEqual(GrowthLifecycle.FlyCatchPoints, plain.Points);
            Assert.Greater(intercept.Points, plain.Points);
            Assert.Greater(kill.Points, intercept.Points);
        }

        [Test, Category("Smoke")]
        public void StagesNeverGoBackDown()
        {
            GrowthLifecycle growth = Adult();
            while (growth.Stage != GrowthStage.ApexElder) growth.RecordKill();
            growth.BecomeAdult();
            growth.Survive(-1000f);
            growth.Survive(float.NaN);
            growth.RecordCatch(false);
            Assert.AreEqual(GrowthStage.ApexElder, growth.Stage);
        }

        [Test, Category("Smoke")]
        public void ANewLifeStartsOver()
        {
            GrowthLifecycle growth = Adult();
            while (growth.Stage != GrowthStage.ApexElder) growth.RecordKill();
            growth.Reset();
            Assert.AreEqual(GrowthStage.Nymph, growth.Stage);
            Assert.AreEqual(0f, growth.Points);
            growth.BecomeAdult();
            Assert.AreEqual(GrowthStage.YoungAdult, growth.Stage);
        }

        [Test]
        public void EachStageLooksBiggerButOnlyModestly()
        {
            Assert.AreEqual(1f, GrowthLifecycle.ModelScale(GrowthStage.YoungAdult));
            float last = 0f;
            for (GrowthStage stage = GrowthStage.Nymph; stage <= GrowthStage.ApexElder; stage++)
            {
                Assert.Greater(GrowthLifecycle.ModelScale(stage), last);
                last = GrowthLifecycle.ModelScale(stage);
            }
            Assert.LessOrEqual(last, 1.2f);
        }
    }
}
