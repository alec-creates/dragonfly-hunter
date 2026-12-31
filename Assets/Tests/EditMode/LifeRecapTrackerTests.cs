using DragonflyHunter.Core;
using NUnit.Framework;
using UnityEngine;

namespace DragonflyHunter.Tests.EditMode
{
    public class LifeRecapTrackerTests
    {
        [Test]
        public void OnlyInterceptCatchesCountAsInterceptKills()
        {
            var tracker = new LifeRecapTracker();
            tracker.RecordCatch(true);
            tracker.RecordCatch(false);
            tracker.RecordKill();
            tracker.RecordCatch(true);
            Assert.AreEqual(2, tracker.InterceptKills);
            Assert.AreEqual(4, tracker.Streak);
        }

        [Test]
        public void TooLongWithoutAKillEndsTheStreakButKeepsTheBest()
        {
            var tracker = new LifeRecapTracker();
            for (int i = 0; i < 3; i++)
            {
                tracker.RecordCatch(false);
                tracker.Tick(LifeRecapTracker.StreakWindowSeconds);
            }
            Assert.AreEqual(3, tracker.Streak, "each catch starts the window again");
            tracker.Tick(0.1f);
            Assert.AreEqual(0, tracker.Streak);
            tracker.RecordKill();
            Assert.AreEqual(1, tracker.Streak);
            Assert.AreEqual(3, tracker.LongestStreak);
        }

        [Test]
        public void AJuvenileRecordsNothing()
        {
            var life = new LifeProgress();
            life.RecordCatch(true);
            life.RecordKill();
            Assert.AreEqual(0, life.Highlights.InterceptKills);
            Assert.AreEqual(0, life.Highlights.LongestStreak);
        }

        [Test]
        public void ANewLifeWipesEverything()
        {
            LifeProgress life = HuntingLife();
            life.MarkBloodlineEarned();
            life.Reset();
            Assert.AreEqual(GrowthStage.Nymph, life.Growth.Stage);
            Assert.AreEqual(0, life.Highlights.InterceptKills);
            Assert.AreEqual(0, life.Highlights.Streak);
            Assert.AreEqual(0, life.Highlights.LongestStreak);
            var next = new LifeRecap();
            life.WriteTo(next, SpeciesId.Dragonfly);
            Assert.AreEqual("Nymph", next.PeakStage);
            Assert.IsFalse(next.BloodlineEarned);
        }

        [Test]
        public void TheRecapSurvivesASave()
        {
            var recap = new LifeRecap { Pending = true, LineageEnded = true, Cause = "Caught by a bird" };
            LifeProgress life = HuntingLife();
            life.Territory.Tick(ApexTerritory.ClaimSeconds, GrowthStage.ApexElder, true, false);
            life.Territory.Tick(ApexTerritory.DefenseGoalSeconds, GrowthStage.ApexElder, true, false);
            life.MarkBloodlineEarned();
            life.WriteTo(recap, SpeciesId.PrayingMantis);
            LifeRecap loaded = JsonUtility.FromJson<LifeRecap>(JsonUtility.ToJson(recap));
            Assert.AreEqual(SpeciesCatalog.Get(SpeciesId.PrayingMantis).Name, loaded.Species);
            Assert.AreEqual("Prime", loaded.PeakStage);
            Assert.AreEqual(1, loaded.InterceptKills);
            Assert.AreEqual(5, loaded.LongestStreak);
            Assert.IsTrue(loaded.TerritoryHeld);
            Assert.IsTrue(loaded.BloodlineEarned);
            Assert.AreEqual("Caught by a bird", loaded.Cause);
        }

        [Test, Category("Smoke")]
        public void AnOldSaveLoadsWithDefaults()
        {
            LifeRecap old = JsonUtility.FromJson<LifeRecap>("{\"Pending\":true,\"LineageEnded\":true,\"Generation\":3}");
            Assert.AreEqual(3, old.Generation);
            Assert.AreEqual("", old.Species);
            Assert.AreEqual("", old.PeakStage);
            Assert.AreEqual(0, old.InterceptKills);
            Assert.AreEqual(0, old.LongestStreak);
            Assert.IsFalse(old.TerritoryHeld);
            Assert.IsFalse(old.BloodlineEarned);
        }

        private static LifeProgress HuntingLife()
        {
            var life = new LifeProgress();
            life.BecomeAdult();
            life.Tick(GrowthLifecycle.PrimePoints / GrowthLifecycle.SurvivalPointsPerSecond);
            life.RecordCatch(true);
            for (int i = 0; i < 4; i++) life.RecordKill();
            return life;
        }
    }
}
