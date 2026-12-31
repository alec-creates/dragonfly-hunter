using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    /// <summary>
    /// How long growing up takes for the hunters the growth numbers were tuned around. A dragonfly's stomach drains about
    /// 2.6 food a second and a fly gives 25, so staying alive already takes about 6.3 flies a minute, and that is the
    /// laziest dragonfly there can be. A kill feeds it a little more than one fly. A mantis has no hunger and grows by kills only.
    /// </summary>
    public class GrowthPacingTests
    {
        private readonly struct Hunter
        {
            public Hunter(float flies, float intercepts, float kills)
            {
                Flies = flies;
                Intercepts = intercepts;
                Kills = kills;
            }

            // Each per minute; Flies are the ones caught without an intercept.
            public float Flies { get; }
            public float Intercepts { get; }
            public float Kills { get; }

            public float PointsPerMinute =>
                Flies * GrowthLifecycle.FlyCatchPoints + Intercepts * GrowthLifecycle.InterceptCatchPoints
                + Kills * GrowthLifecycle.BugKillPoints + 60f * GrowthLifecycle.SurvivalPointsPerSecond;

            public float MinutesToPrime => GrowthLifecycle.PrimePoints / PointsPerMinute;
            public float MinutesToElder => GrowthLifecycle.ApexElderPoints / PointsPerMinute;
        }

        private static readonly Hunter LazyDragonfly = new Hunter(6.3f, 0f, 0f);
        private static readonly Hunter AverageDragonfly = new Hunter(4f, 2f, 0.5f);
        private static readonly Hunter StrongDragonfly = new Hunter(3f, 5f, 1f);
        private static readonly Hunter HidingMantis = new Hunter(0f, 0f, 0f);
        private static readonly Hunter AverageMantis = new Hunter(0f, 0f, 1f);
        private static readonly Hunter StrongMantis = new Hunter(0f, 0f, 2f);

        [Test]
        public void AnAverageHunterIsPrimeInSixToEightMinutesAndElderInFifteenToTwenty()
        {
            foreach (Hunter hunter in new[] { AverageDragonfly, AverageMantis })
            {
                // Dragonfly: 34.25 points a minute, 6.4 and 16.1 minutes. Mantis: 28.75 points, 7.7 and 19.1 minutes.
                Assert.That(hunter.MinutesToPrime, Is.InRange(6f, 8f));
                Assert.That(hunter.MinutesToElder, Is.InRange(15f, 20f));
            }
        }

        [Test]
        public void AStrongHunterIsMuchFasterButStillHasALifeToLose()
        {
            foreach (Hunter hunter in new[] { StrongDragonfly, StrongMantis })
            {
                // Dragonfly: 59.75 points a minute, 3.7 and 9.2 minutes. Mantis: 53.75 points, 4.1 and 10.2 minutes.
                Assert.That(hunter.MinutesToPrime, Is.InRange(3f, 5f));
                Assert.That(hunter.MinutesToElder, Is.InRange(8f, 12f));
            }
        }

        [Test]
        public void PlayingSafeTakesTwiceAsLongAndHidingGoesNowhere()
        {
            // 16.35 points a minute: 13.5 and 33.6 minutes.
            Assert.Greater(LazyDragonfly.MinutesToPrime, AverageDragonfly.MinutesToPrime * 2f);
            Assert.Greater(LazyDragonfly.MinutesToElder, 30f);
            // 3.75 points a minute: 59 minutes to Prime.
            Assert.Greater(HidingMantis.MinutesToPrime, 45f);
        }

        [Test]
        public void OneInterceptBeatsTwoPlainCatchesAndOneKillBeatsMinutesOfWaiting()
        {
            Assert.Greater(GrowthLifecycle.InterceptCatchPoints, GrowthLifecycle.FlyCatchPoints * 2f);
            Assert.Greater(GrowthLifecycle.BugKillPoints, GrowthLifecycle.SurvivalPointsPerSecond * 60f * 5f);
        }

        [Test]
        public void ALifePlayedOutMinuteByMinuteAgreesWithTheRates()
        {
            var growth = new GrowthLifecycle();
            growth.BecomeAdult();
            int prime = 0, elder = 0;
            for (int minute = 1; minute <= 30; minute++)
            {
                growth.Survive(60f);
                for (int i = 0; i < 4; i++) growth.RecordCatch(false);
                for (int i = 0; i < 2; i++) growth.RecordCatch(true);
                if (minute % 2 == 0) growth.RecordKill();
                if (prime == 0 && growth.Stage == GrowthStage.Prime) prime = minute;
                if (elder == 0 && growth.Stage == GrowthStage.ApexElder) elder = minute;
            }
            Assert.That(prime, Is.InRange(6, 8));
            Assert.That(elder, Is.InRange(15, 20));
        }
    }
}
