using System;
using System.IO;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class SessionLogTests
    {
        // The log keeps its file open for writing, so on Windows a plain File.ReadAllText (FileShare.Read) is refused.
        private static string ReadShared(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var reader = new StreamReader(stream))
                return reader.ReadToEnd();
        }

        private static string[] ReadSharedLines(string path)
        {
            var lines = new System.Collections.Generic.List<string>();
            using (var reader = new StringReader(ReadShared(path)))
                for (string line = reader.ReadLine(); line != null; line = reader.ReadLine()) lines.Add(line);
            return lines.ToArray();
        }

        [Test]
        public void SessionStart_RecordsRole_AndPrefersPlayerVersionFromBuildInfo()
        {
            using (var fx = new DiagnosticsTestSupport())
            {
                Directory.CreateDirectory(fx.Streaming);
                File.WriteAllText(Path.Combine(fx.Streaming, DiagnosticsLayout.BuildInfoFileName),
                    "{\n  \"version\": \"0.1.0\",\n  \"playerVersion\": \"0.1.0-dev\",\n  \"commit\": \"abc1234\",\n"
                    + "  \"label\": \"0.1.0-dev+abc1234\",\n  \"development\": true\n}\n");

                using (SessionLog log = Open(fx, SessionRole.Host, fx.Streaming))
                {
                    string text = ReadShared(log.FilePath);
                    StringAssert.Contains("\"kind\":\"" + SessionEventKind.SessionStart + "\"", text);
                    StringAssert.Contains("\"role\":\"Host\"", text);
                    StringAssert.Contains("\"buildFound\":true", text);
                    StringAssert.Contains("\"buildVersion\":\"0.1.0-dev\"", text);
                    StringAssert.Contains("\"buildLabel\":\"0.1.0-dev+abc1234\"", text);
                    StringAssert.Contains("\"buildCommit\":\"abc1234\"", text);
                    StringAssert.Contains("\"development\":true", text);
                }
            }
        }

        [Test]
        public void MissingOrCorruptBuildInfo_StillStartsTheSession()
        {
            using (var fx = new DiagnosticsTestSupport())
            {
                using (SessionLog missing = Open(fx, SessionRole.Solo, fx.Streaming))
                {
                    string text = ReadShared(missing.FilePath);
                    StringAssert.Contains("\"role\":\"Solo\"", text);
                    StringAssert.Contains("\"buildFound\":false", text);
                    StringAssert.Contains("\"buildVersion\":\"\"", text);
                }

                fx.Advance(TimeSpan.FromSeconds(1));
                Directory.CreateDirectory(fx.Streaming);
                File.WriteAllText(Path.Combine(fx.Streaming, DiagnosticsLayout.BuildInfoFileName), "{");
                using (SessionLog corrupt = Open(fx, SessionRole.Client, fx.Streaming))
                {
                    string text = ReadShared(corrupt.FilePath);
                    StringAssert.Contains("\"role\":\"Client\"", text);
                    StringAssert.Contains("\"buildFound\":false", text);
                }
            }
        }

        [Test]
        public void LinesAreAppendOnly_AndAQuotedReasonStaysOnOneLine()
        {
            using (var fx = new DiagnosticsTestSupport())
            using (SessionLog log = Open(fx, SessionRole.Solo))
            {
                string afterStart = ReadShared(log.FilePath);
                Assert.IsTrue(log.RecordSpecies(SpeciesId.Dragonfly));
                string afterSpecies = ReadShared(log.FilePath);
                Assert.IsTrue(afterSpecies.StartsWith(afterStart, StringComparison.Ordinal));
                Assert.Greater(afterSpecies.Length, afterStart.Length);

                Assert.IsTrue(log.RecordDisconnect("lost \"relay\"\r\nmid join"));
                string[] lines = ReadSharedLines(log.FilePath);
                Assert.AreEqual(3, lines.Length);
                StringAssert.Contains("lost \\\"relay\\\"", lines[2]);
                StringAssert.DoesNotContain("\n", lines[2]);
            }
        }

        [Test]
        public void LifeEnd_UsesLifeScoreRules_AndIgnoresASecondFinish()
        {
            using (var fx = new DiagnosticsTestSupport())
            using (SessionLog log = Open(fx, SessionRole.Host))
            {
                LifeScoreConfig config = new LifeScoreConfig(
                    10f, 100, 7, 8, 9, 2, 5, 5f, 50, 5f, 50, 4, 3);
                var life = new LifeRecord
                {
                    BugId = 4,
                    Species = SpeciesId.Dragonfly,
                    WasPlayer = true,
                    HasStage = true,
                    HighestStage = LifeStageId.Adult,
                    HighestInstar = 1,
                    SecondsAlive = 25f,
                    DamageDealt = 10f,
                    EggsLaid = 1,
                    NpcKillEcoPoints = 3,
                    IsComplete = true,
                    Cause = DeathCause.Eaten,
                    HasKiller = true,
                    KillerSpecies = SpeciesId.PrayingMantis,
                    KillerWasPlayer = false,
                    KillerLineageId = 2,
                };
                LifeScoreBreakdown score = LifeScoreRules.Score(life, config);

                Assert.IsTrue(log.BeginLife(4, SpeciesId.Dragonfly));
                Assert.IsTrue(log.RecordKill(4, SpeciesId.Moth, false, 4));
                Assert.IsTrue(log.EndLife(life, config));
                Assert.IsFalse(log.EndLife(life, config));

                string text = ReadShared(log.FilePath);
                StringAssert.Contains("\"recapTotal\":" + score.RecapTotal.ToString(), text);
                StringAssert.Contains("\"bankAtDeath\":" + score.BankAtDeath.ToString(), text);
                StringAssert.Contains("\"alreadyBanked\":" + score.AlreadyBanked.ToString(), text);
                StringAssert.Contains("\"killerSpecies\":\"PrayingMantis\"", text);
                StringAssert.Contains("\"victimSpecies\":\"Moth\"", text);
                Assert.AreNotEqual(0, score.RecapTotal);

                var starved = new LifeRecord
                {
                    BugId = 5,
                    Species = SpeciesId.Moth,
                    SecondsAlive = 12f,
                    Cause = DeathCause.Starved,
                    HasKiller = false,
                    KillerSpecies = SpeciesId.Dragonfly,
                };
                Assert.IsTrue(log.EndLife(starved, config));
                string starvedLine = ReadSharedLines(log.FilePath)[4];
                StringAssert.Contains("\"hasKiller\":false", starvedLine);
                StringAssert.DoesNotContain("killerSpecies", starvedLine);
            }
        }

        [Test]
        public void SaveLoad_WritesOneLineWithTheStatusVersionAndDetail()
        {
            using (var fx = new DiagnosticsTestSupport())
            using (SessionLog log = Open(fx, SessionRole.Solo))
            {
                Assert.IsTrue(log.RecordSaveLoad(SaveLoadStatus.Upgraded, 0, "Kept the \"account\"\r\nnew lineage"));
                Assert.IsFalse(log.RecordSaveLoad((SaveLoadStatus)99, 0, ""));

                string[] lines = ReadSharedLines(log.FilePath);
                Assert.AreEqual(2, lines.Length);
                StringAssert.Contains("\"kind\":\"" + SessionEventKind.SaveLoad + "\"", lines[1]);
                StringAssert.Contains("\"saveStatus\":\"Upgraded\"", lines[1]);
                StringAssert.Contains("\"saveVersion\":0", lines[1]);
                StringAssert.Contains("Kept the \\\"account\\\"", lines[1]);
            }
        }

        [Test]
        public void BadSamplesAndUnknownSpecies_AreNotWritten()
        {
            using (var fx = new DiagnosticsTestSupport())
            using (SessionLog log = Open(fx, SessionRole.Solo))
            {
                Assert.IsFalse(log.RecordSpecies((SpeciesId)99));
                Assert.IsFalse(log.RecordFps(float.NaN, 10));
                Assert.IsFalse(log.RecordFps(-1f, 10));
                Assert.IsFalse(log.RecordFps(30f, 0));
                Assert.IsTrue(log.RecordFps(59.5f, 120));
                Assert.IsTrue(log.RecordRejoin());
                string[] lines = ReadSharedLines(log.FilePath);
                Assert.AreEqual(3, lines.Length);
                StringAssert.Contains("\"kind\":\"" + SessionEventKind.Fps + "\"", lines[1]);
                StringAssert.Contains("\"kind\":\"" + SessionEventKind.Rejoin + "\"", lines[2]);
            }
        }

        [Test]
        public void CallsBeforeBegin_AndASecondBegin_DoNotWrite()
        {
            using (var fx = new DiagnosticsTestSupport())
            {
                var log = new SessionLog(new SessionLogOptions(fx.Sessions), fx.Clock);
                Assert.IsFalse(log.RecordRejoin());
                Assert.IsFalse(log.End());
                Assert.IsTrue(log.Begin(new SessionStart(SessionRole.Solo, "")));
                Assert.IsFalse(log.Begin(new SessionStart(SessionRole.Host, "")));
                Assert.Throws<ArgumentNullException>(() => log.EndLife(null, LifeScoreConfig.CreateDefault()));
                Assert.Throws<ArgumentNullException>(() => log.EndLife(new LifeRecord(), null));
                log.Dispose();
                Assert.IsFalse(log.RecordRejoin());
                string text = ReadShared(log.FilePath);
                StringAssert.Contains(SessionEventKind.SessionEnd, text);
                log.Dispose();
            }
        }

        [Test]
        public void Rotation_KeepsTheNewestSessions_AndTheFileStopsAtItsCap()
        {
            using (var fx = new DiagnosticsTestSupport())
            {
                string firstId = WriteShortSession(fx);
                fx.Advance(TimeSpan.FromSeconds(1));
                string secondId = WriteShortSession(fx);
                fx.Advance(TimeSpan.FromSeconds(1));
                string thirdId = WriteShortSession(fx);

                string[] files = Directory.GetFiles(fx.Sessions, "*.jsonl");
                Assert.AreEqual(2, files.Length);
                string combined = File.ReadAllText(files[0]) + File.ReadAllText(files[1]);
                StringAssert.DoesNotContain(firstId, combined);
                StringAssert.Contains(secondId, combined);
                StringAssert.Contains(thirdId, combined);
            }
        }

        [Test]
        public void SessionFile_DoesNotGrowPastItsCap_AndNeverSplitsALine()
        {
            using (var fx = new DiagnosticsTestSupport())
            {
                var options = new SessionLogOptions(fx.Sessions, 2, 700, 700);
                var log = new SessionLog(options, fx.Clock);
                Assert.IsTrue(log.Begin(new SessionStart(SessionRole.Solo, "")));
                int accepted = 0;
                int rejected = 0;
                for (int i = 0; i < 30; i++)
                {
                    if (log.RecordRejoin()) accepted++;
                    else rejected++;
                }
                log.Dispose();
                Assert.Greater(accepted, 0);
                Assert.Greater(rejected, 0);
                var info = new FileInfo(log.FilePath);
                Assert.LessOrEqual(info.Length, 700);
                string[] lines = ReadSharedLines(log.FilePath);
                for (int i = 0; i < lines.Length; i++)
                {
                    StringAssert.StartsWith("{", lines[i]);
                    StringAssert.EndsWith("}", lines[i]);
                }
            }
        }

        [Test]
        public void ACapSmallerThanOneLine_RefusesTheSession()
        {
            using (var fx = new DiagnosticsTestSupport())
            {
                var log = new SessionLog(new SessionLogOptions(fx.Sessions, 1, 32, 32), fx.Clock);
                Assert.IsFalse(log.Begin(new SessionStart(SessionRole.Solo, "")));
                Assert.IsFalse(Directory.Exists(fx.Sessions) && Directory.GetFiles(fx.Sessions, "*.jsonl").Length > 0);
            }
        }

        private static SessionLog Open(DiagnosticsTestSupport fx, SessionRole role, string streaming = null)
        {
            var log = new SessionLog(new SessionLogOptions(fx.Sessions), fx.Clock);
            Assert.IsTrue(log.Begin(new SessionStart(role, streaming ?? "")));
            return log;
        }

        private static string WriteShortSession(DiagnosticsTestSupport fx)
        {
            var options = new SessionLogOptions(fx.Sessions, 2, 20000, 2000);
            var log = new SessionLog(options, fx.Clock);
            Assert.IsTrue(log.Begin(new SessionStart(SessionRole.Solo, "")));
            string id = log.SessionId;
            log.Dispose();
            return id;
        }
    }
}
