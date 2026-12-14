using System.IO;
using System.Text;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class PlaytestStatsTests
    {
        [Test]
        public void Summarize_TotalsSessionsLivesKillsDeathsAndFps()
        {
            using (var fx = new DiagnosticsTestSupport())
            {
                Directory.CreateDirectory(fx.Sessions);
                File.WriteAllText(Path.Combine(fx.Sessions, "a.jsonl"),
                    "{\"kind\":\"session_start\"}\n"
                    + "{\"kind\":\"kill\",\"victimSpecies\":\"Moth\"}\n"
                    + "{\"kind\":\"kill\",\"victimSpecies\":\"Moth\"}\n"
                    + "{\"kind\":\"kill\",\"victimSpecies\":\"Moth\"}\n"
                    + "{\"kind\":\"kill\",\"victimSpecies\":\"Dragonfly\"}\n"
                    + "{\"kind\":\"life_end\",\"secondsAlive\":10,\"cause\":\"Eaten\",\"recapTotal\":4}\n"
                    + "{\"kind\":\"life_end\",\"secondsAlive\":30,\"cause\":\"Starved\",\"recapTotal\":6}\n"
                    + "not json\n"
                    + "{\"kind\":\"life_end\",\"secondsAlive\":20,\"cause\":\"Eaten\",\"recapTotal\":1}\n"
                    + "{\"kind\":\"life_end\",\"secondsAlive\":40,\"cause\":\"None\",\"recapTotal\":8}\n"
                    + "{\"kind\":\"fps\",\"averageFps\":50,\"fpsSamples\":10}\n"
                    + "{\"kind\":\"fps\",\"averageFps\":70,\"fpsSamples\":30}\n");
                File.WriteAllText(Path.Combine(fx.Sessions, "b.jsonl"),
                    "{\"kind\":\"session_start\"}\n"
                    + "{\"kind\":\"kill\",\"victimSpecies\":\"NotABug\"}\n"
                    + "{\"kind\":\"kill\",\"victimSpecies\":\"Dragonfly\"}\n");

                PlaytestStats stats = PlaytestStats.Summarize(fx.Sessions);
                Assert.IsTrue(stats.FoundDirectory);
                Assert.AreEqual(2, stats.SessionCount);
                Assert.AreEqual(4, stats.LifeCount);
                Assert.AreEqual(25d, stats.AverageLifeSeconds);
                Assert.AreEqual(19L, stats.TotalRecapEcoPoints);
                Assert.AreEqual(2, stats.KillsBySpecies.Count);
                Assert.AreEqual(SpeciesId.Moth, stats.KillsBySpecies[0].Species);
                Assert.AreEqual(3, stats.KillsBySpecies[0].Kills);
                Assert.AreEqual(SpeciesId.Dragonfly, stats.KillsBySpecies[1].Species);
                Assert.AreEqual(2, stats.KillsBySpecies[1].Kills);
                Assert.AreEqual(2, stats.DeathCauses.Count);
                Assert.AreEqual(DeathCause.Eaten, stats.DeathCauses[0].Cause);
                Assert.AreEqual(2, stats.DeathCauses[0].Count);
                Assert.AreEqual(DeathCause.Starved, stats.DeathCauses[1].Cause);
                Assert.AreEqual(1, stats.DeathCauses[1].Count);
                Assert.IsTrue(stats.HasFps);
                Assert.AreEqual(65d, stats.AverageFps);
                Assert.AreEqual(40L, stats.FpsFrames);
                Assert.AreEqual(1, stats.SkippedLines);
                StringAssert.Contains("Sessions: 2", stats.Format());
                StringAssert.Contains("Moth: 3", stats.Format());
                StringAssert.DoesNotContain("None:", stats.Format());
            }
        }

        [Test]
        public void TiedCounts_SortByName()
        {
            using (var fx = new DiagnosticsTestSupport())
            {
                Directory.CreateDirectory(fx.Sessions);
                File.WriteAllText(Path.Combine(fx.Sessions, "ties.jsonl"),
                    "{\"kind\":\"kill\",\"victimSpecies\":\"PrayingMantis\"}\n"
                    + "{\"kind\":\"kill\",\"victimSpecies\":\"Dragonfly\"}\n"
                    + "{\"kind\":\"life_end\",\"secondsAlive\":1,\"cause\":\"Environment\"}\n"
                    + "{\"kind\":\"life_end\",\"secondsAlive\":1,\"cause\":\"Eaten\"}\n");
                PlaytestStats stats = PlaytestStats.Summarize(fx.Sessions);
                Assert.AreEqual(SpeciesId.Dragonfly, stats.KillsBySpecies[0].Species);
                Assert.AreEqual(SpeciesId.PrayingMantis, stats.KillsBySpecies[1].Species);
                Assert.AreEqual(DeathCause.Eaten, stats.DeathCauses[0].Cause);
                Assert.AreEqual(DeathCause.Environment, stats.DeathCauses[1].Cause);
            }
        }

        [Test]
        public void SessionLogOutput_MatchesTheSummarizer()
        {
            using (var fx = new DiagnosticsTestSupport())
            {
                var config = LifeScoreConfig.CreateDefault();
                using (var log = new SessionLog(new SessionLogOptions(fx.Sessions), fx.Clock))
                {
                    Assert.IsTrue(log.Begin(new SessionStart(SessionRole.Solo, "")));
                    Assert.IsTrue(log.RecordKill(1, SpeciesId.Moth, false, 4));
                    var life = new LifeRecord
                    {
                        BugId = 1,
                        Species = SpeciesId.Dragonfly,
                        WasPlayer = true,
                        HasStage = true,
                        HighestStage = LifeStageId.Adult,
                        SecondsAlive = 24f,
                        IsComplete = true,
                        Cause = DeathCause.Environment,
                    };
                    Assert.IsTrue(log.EndLife(life, config));
                    Assert.IsTrue(log.RecordFps(60f, 30));
                }

                PlaytestStats stats = PlaytestStats.Summarize(fx.Sessions);
                Assert.AreEqual(1, stats.SessionCount);
                Assert.AreEqual(1, stats.LifeCount);
                Assert.AreEqual(24d, stats.AverageLifeSeconds, 0.001d);
                Assert.AreEqual(1, stats.KillsBySpecies.Count);
                Assert.AreEqual(SpeciesId.Moth, stats.KillsBySpecies[0].Species);
                Assert.AreEqual(DeathCause.Environment, stats.DeathCauses[0].Cause);
                Assert.AreEqual(60d, stats.AverageFps, 0.001d);
                LifeScoreBreakdown score = LifeScoreRules.Score(new LifeRecord
                {
                    Species = SpeciesId.Dragonfly,
                    HasStage = true,
                    HighestStage = LifeStageId.Adult,
                    SecondsAlive = 24f,
                }, config);
                Assert.AreEqual(score.RecapTotal, stats.TotalRecapEcoPoints);
            }
        }

        [Test]
        public void MissingDirectory_IsAnEmptySummary_AndABlankPathThrows()
        {
            using (var fx = new DiagnosticsTestSupport())
            {
                PlaytestStats missing = PlaytestStats.Summarize(Path.Combine(fx.Root, "nope"));
                Assert.IsFalse(missing.FoundDirectory);
                Assert.AreEqual(0, missing.SessionCount);
                Assert.AreEqual("n/a", Slice(missing.Format(), "Average life"));
                Assert.Throws<System.ArgumentException>(() => PlaytestStats.Summarize("  "));
            }
        }

        [Test]
        public void AnOverlongLine_IsSkipped_AndTheNextLineStillCounts()
        {
            using (var fx = new DiagnosticsTestSupport())
            {
                Directory.CreateDirectory(fx.Sessions);
                const int overlong = (64 * 1024) + 50;
                var builder = new StringBuilder(overlong + 8);
                builder.Append('x', overlong);
                builder.Append('\n');
                builder.Append("{\"kind\":\"session_start\"}\n");
                File.WriteAllText(Path.Combine(fx.Sessions, "long.jsonl"), builder.ToString());
                PlaytestStats stats = PlaytestStats.Summarize(fx.Sessions);
                Assert.AreEqual(1, stats.SessionCount);
                Assert.AreEqual(1, stats.SkippedLines);
            }
        }

        private static string Slice(string report, string label)
        {
            string prefix = label + ": ";
            int start = report.IndexOf(prefix, System.StringComparison.Ordinal);
            Assert.GreaterOrEqual(start, 0);
            start += prefix.Length;
            int end = report.IndexOf('\n', start);
            return report.Substring(start, end - start);
        }
    }
}
