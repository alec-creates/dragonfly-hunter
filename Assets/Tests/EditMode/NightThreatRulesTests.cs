using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class NightThreatRulesTests
    {
        private static readonly MarshRunClock Clock = new MarshRunClock();

        [TestCase(0.0)]
        [TestCase(60.0)]
        [TestCase(300.0)]
        [TestCase(599.9)]
        public void DawnAndMiddayAreTheNormalMarsh(double elapsed)
        {
            Assert.AreEqual(0f, NightThreatRules.Level(Clock, elapsed));
        }

        [Test]
        public void NoClockMeansNoEscalation()
        {
            Assert.AreEqual(0f, NightThreatRules.Level(null, 5000.0));
        }

        [Test]
        public void DuskStepsUpSharplyAndKeepsClimbing()
        {
            Assert.AreEqual(NightThreatRules.DuskStartLevel, NightThreatRules.Level(Clock, 600.0), 1e-5f);
            Assert.AreEqual(0.375f, NightThreatRules.Level(Clock, 720.0), 1e-5f);
            Assert.AreEqual(NightThreatRules.DuskEndLevel, NightThreatRules.Level(Clock, 839.999), 1e-3f);
        }

        [Test]
        public void NightJumpsAgainAndReachesFullAtTheEndOfTheRun()
        {
            Assert.AreEqual(NightThreatRules.NightStartLevel, NightThreatRules.Level(Clock, 840.0), 1e-5f);
            Assert.AreEqual(0.85f, NightThreatRules.Level(Clock, 870.0), 1e-5f);
            Assert.AreEqual(1f, NightThreatRules.Level(Clock, 900.0), 1e-5f);
            Assert.AreEqual(1f, NightThreatRules.Level(Clock, 3600.0), 1e-5f);
        }

        [Test]
        public void TheLevelNeverDropsAsTheRunGoesOn()
        {
            float last = 0f;
            for (double t = 0.0; t <= 1200.0; t += 0.5)
            {
                float level = NightThreatRules.Level(Clock, t);
                Assert.GreaterOrEqual(level, last, "dropped at " + t);
                last = level;
            }
        }

        [TestCase(0f)]
        [TestCase(0.25f)]
        [TestCase(0.5f)]
        [TestCase(-1f)]
        [TestCase(float.NaN)]
        public void InTheLoopingDayBirdsAreCalmUntilSunset(float dusk)
        {
            Assert.AreEqual(0f, NightThreatRules.LevelInLight(dusk));
        }

        [Test]
        public void ALoopingNightIsAMildShiftThatEndsBySunrise()
        {
            const float cycle = 540f;
            float strongest = 0f;
            for (double t = 0.0; t <= cycle * 4.0; t += 1.0)
            {
                float phase = MarshDayLoop.PhaseAt(t, cycle, 0f);
                float level = NightThreatRules.LevelInLight(MarshDayLoop.LookAt(phase));
                Assert.LessOrEqual(level, NightThreatRules.LoopNightLevel + 1e-5f);
                if (phase < 0.24f || phase > 0.76f) Assert.AreEqual(0f, level, 1e-4f, "still dangerous by day at " + t);
                strongest = level > strongest ? level : strongest;
            }
            Assert.AreEqual(NightThreatRules.LoopNightLevel, strongest, 1e-3f, "it never builds up from night to night");
            Assert.AreEqual(0, NightThreatRules.ExtraBirds(strongest));
            Assert.LessOrEqual(NightThreatRules.ExtraDives(strongest), 1);
            Assert.Less(NightThreatRules.TurnRateScale(strongest), 1.45f);
        }

        [Test]
        public void EveryCurveIsExactlyTheDayValueAtLevelZero()
        {
            Assert.AreEqual(1f, NightThreatRules.VisitIntervalScale(0f));
            Assert.AreEqual(0, NightThreatRules.ExtraBirds(0f));
            Assert.AreEqual(0, NightThreatRules.ExtraDives(0f));
            Assert.AreEqual(1f, NightThreatRules.DetectRangeScale(0f));
            Assert.AreEqual(1f, NightThreatRules.DiveSpeedScale(0f));
            Assert.AreEqual(1f, NightThreatRules.TurnRateScale(0f));
            Assert.AreEqual(1f, NightThreatRules.HoverScale(0f));
            Assert.AreEqual(1f, NightThreatRules.WarningSecondsScale(0f));
            Assert.AreEqual(1f, NightThreatRules.CooldownScale(0f));
            Assert.AreEqual(1f, NightThreatRules.PatienceScale(0f));
            Assert.AreEqual(0.4f, NightThreatRules.MothOnlyVisitRate(0.4f, 0f), 1e-6f);
            Assert.AreEqual(0f, NightThreatRules.WarningIntensity(0f));
        }

        [Test]
        public void DuskBirdsAreHarderButStillDodgeable()
        {
            float early = NightThreatRules.Level(Clock, 600.0);
            float late = NightThreatRules.Level(Clock, 839.0);
            Assert.That(NightThreatRules.VisitIntervalScale(early), Is.InRange(0.7f, 0.85f));
            Assert.That(NightThreatRules.VisitIntervalScale(late), Is.InRange(0.5f, 0.6f));
            Assert.That(NightThreatRules.TurnRateScale(early), Is.InRange(1.05f, 1.15f));
            Assert.That(NightThreatRules.TurnRateScale(late), Is.LessThan(1.45f));
            Assert.AreEqual(0, NightThreatRules.ExtraBirds(late));
            Assert.AreEqual(1, NightThreatRules.ExtraDives(late));
        }

        [Test]
        public void NightBirdsAreRelentless()
        {
            float nightfall = NightThreatRules.Level(Clock, 840.0);
            float deep = NightThreatRules.Level(Clock, 900.0);
            Assert.AreEqual(1, NightThreatRules.ExtraBirds(nightfall));
            Assert.AreEqual(2, NightThreatRules.ExtraBirds(deep));
            Assert.AreEqual(2, NightThreatRules.ExtraDives(deep));
            Assert.AreEqual(0.12f, NightThreatRules.VisitIntervalScale(deep), 1e-5f);
            Assert.AreEqual(2.6f, NightThreatRules.TurnRateScale(deep), 1e-5f);
            Assert.AreEqual(1.45f, NightThreatRules.DiveSpeedScale(deep), 1e-5f);
            Assert.AreEqual(1.6f, NightThreatRules.DetectRangeScale(deep), 1e-5f);
            Assert.AreEqual(0.1f, NightThreatRules.CooldownScale(deep), 1e-5f);
            Assert.AreEqual(4f, NightThreatRules.PatienceScale(deep), 1e-5f);
            Assert.AreEqual(1f, NightThreatRules.MothOnlyVisitRate(0.4f, deep), 1e-5f);
            Assert.AreEqual(1f, NightThreatRules.WarningIntensity(deep));
        }

        [Test]
        public void TheWarningShrinksButNeverDisappears()
        {
            Assert.AreEqual(0.55f, NightThreatRules.WarningSecondsScale(1f), 1e-5f);
            Assert.Greater(NightThreatRules.WarningSecondsScale(1f), 0f);
            Assert.AreEqual(0.25f, NightThreatRules.HoverScale(1f), 1e-5f);
        }

        [Test]
        public void CurvesRampMonotonicallyWithTheLevel()
        {
            float lastInterval = 2f, lastTurn = 0f, lastSpeed = 0f, lastCooldown = 2f;
            int lastBirds = 0, lastDives = 0;
            for (int i = 0; i <= 100; i++)
            {
                float level = i / 100f;
                Assert.LessOrEqual(NightThreatRules.VisitIntervalScale(level), lastInterval);
                Assert.GreaterOrEqual(NightThreatRules.TurnRateScale(level), lastTurn);
                Assert.GreaterOrEqual(NightThreatRules.DiveSpeedScale(level), lastSpeed);
                Assert.LessOrEqual(NightThreatRules.CooldownScale(level), lastCooldown);
                Assert.GreaterOrEqual(NightThreatRules.ExtraBirds(level), lastBirds);
                Assert.GreaterOrEqual(NightThreatRules.ExtraDives(level), lastDives);
                lastInterval = NightThreatRules.VisitIntervalScale(level);
                lastTurn = NightThreatRules.TurnRateScale(level);
                lastSpeed = NightThreatRules.DiveSpeedScale(level);
                lastCooldown = NightThreatRules.CooldownScale(level);
                lastBirds = NightThreatRules.ExtraBirds(level);
                lastDives = NightThreatRules.ExtraDives(level);
            }
        }

        [Test]
        public void OutOfRangeLevelsAreClamped()
        {
            Assert.AreEqual(NightThreatRules.TurnRateScale(1f), NightThreatRules.TurnRateScale(5f));
            Assert.AreEqual(1f, NightThreatRules.TurnRateScale(-3f));
            Assert.AreEqual(1f, NightThreatRules.TurnRateScale(float.NaN));
            Assert.AreEqual(0, NightThreatRules.ExtraBirds(float.NaN));
        }
    }
}
