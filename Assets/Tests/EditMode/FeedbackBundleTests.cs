using System;
using System.IO;
using System.IO.Compression;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class FeedbackBundleTests
    {
        [Test]
        public void Bundle_WritesFolderAndZip_WithLogsStampSummaryAndNote()
        {
            using (var fx = new DiagnosticsTestSupport())
            {
                Directory.CreateDirectory(fx.Streaming);
                string buildInfo = "{\"playerVersion\":\"0.1.0\"}\n";
                File.WriteAllText(Path.Combine(fx.Streaming, DiagnosticsLayout.BuildInfoFileName), buildInfo);

                string errorPath = DiagnosticsLayout.ErrorsFile(fx.Root);
                var errors = new ErrorLogCapture(new ErrorLogOptions(errorPath), fx.Clock);
                Assert.IsTrue(errors.Record(DiagnosticLogSeverity.Error, "boom", "at Play"));

                using (var log = new SessionLog(new SessionLogOptions(fx.Sessions), fx.Clock))
                {
                    Assert.IsTrue(log.Begin(new SessionStart(SessionRole.Client, fx.Streaming)));
                    Assert.IsTrue(log.RecordSpecies(SpeciesId.Moth));
                }

                const string summary = "Windows 11 / RTX 3060";
                const string note = "The fish ate me in the nursery.";
                FeedbackResult result = FeedbackBundle.Create(new FeedbackRequest(
                    fx.Root, fx.Streaming, summary, note, new DateTime(2026, 12, 14, 5, 0, 0, DateTimeKind.Utc)));

                Assert.IsTrue(result.Succeeded, result.Detail);
                Assert.IsTrue(Directory.Exists(result.FolderPath));
                Assert.IsTrue(File.Exists(result.ZipPath));
                StringAssert.Contains("feedback", result.FolderPath);
                StringAssert.Contains("20261214T050000Z", result.FolderPath);
                Assert.AreEqual(summary, File.ReadAllText(Path.Combine(result.FolderPath, FeedbackBundle.SystemFileName)));
                Assert.AreEqual(note, File.ReadAllText(Path.Combine(result.FolderPath, FeedbackBundle.NoteFileName)));
                Assert.AreEqual(buildInfo, File.ReadAllText(Path.Combine(result.FolderPath, DiagnosticsLayout.BuildInfoFileName)));
                Assert.IsTrue(File.Exists(Path.Combine(result.FolderPath, DiagnosticsLayout.ErrorsFileName)));
                Assert.AreEqual(1, Directory.GetFiles(Path.Combine(result.FolderPath, DiagnosticsLayout.SessionsFolderName), "*.jsonl").Length);

                using (ZipArchive zip = ZipFile.OpenRead(result.ZipPath))
                {
                    Assert.IsNotNull(zip.GetEntry(FeedbackBundle.SystemFileName));
                    Assert.IsNotNull(zip.GetEntry(FeedbackBundle.NoteFileName));
                    Assert.IsNotNull(zip.GetEntry(DiagnosticsLayout.BuildInfoFileName));
                    Assert.IsNotNull(zip.GetEntry(DiagnosticsLayout.ErrorsFileName));
                    Assert.IsNotNull(zip.GetEntry(FeedbackBundle.ManifestFileName));
                    bool sawSession = false;
                    for (int i = 0; i < zip.Entries.Count; i++)
                    {
                        if (zip.Entries[i].FullName.StartsWith(DiagnosticsLayout.SessionsFolderName + "/", StringComparison.Ordinal)
                            && zip.Entries[i].FullName.EndsWith(".jsonl", StringComparison.Ordinal))
                            sawSession = true;
                    }
                    Assert.IsTrue(sawSession);
                    using (var reader = new StreamReader(zip.GetEntry(FeedbackBundle.SystemFileName).Open()))
                        Assert.AreEqual(summary, reader.ReadToEnd());
                }
            }
        }

        [Test]
        public void EmptyLogs_StillProduceAFolder_AndOmitABlankNote()
        {
            using (var fx = new DiagnosticsTestSupport())
            {
                FeedbackResult result = FeedbackBundle.Create(new FeedbackRequest(
                    fx.Root, "", "os", "  ", new DateTime(2026, 12, 14, 5, 0, 0, DateTimeKind.Utc)));
                Assert.IsTrue(result.Succeeded, result.Detail);
                Assert.IsTrue(File.Exists(Path.Combine(result.FolderPath, FeedbackBundle.SystemFileName)));
                Assert.IsFalse(File.Exists(Path.Combine(result.FolderPath, FeedbackBundle.NoteFileName)));
                Assert.IsFalse(File.Exists(Path.Combine(result.FolderPath, DiagnosticsLayout.BuildInfoFileName)));
                Assert.IsTrue(File.Exists(result.ZipPath));
            }
        }

        [Test]
        public void ALongNote_IsCappedAndMarked()
        {
            using (var fx = new DiagnosticsTestSupport())
            {
                string note = new string('n', FeedbackBundle.MaxNoteChars + 25);
                FeedbackResult result = FeedbackBundle.Create(new FeedbackRequest(
                    fx.Root, "", "os", note, new DateTime(2026, 12, 14, 5, 0, 0, DateTimeKind.Utc)));
                string written = File.ReadAllText(Path.Combine(result.FolderPath, FeedbackBundle.NoteFileName));
                StringAssert.StartsWith(new string('n', FeedbackBundle.MaxNoteChars), written);
                StringAssert.Contains("[truncated]", written);
                string manifest = File.ReadAllText(Path.Combine(result.FolderPath, FeedbackBundle.ManifestFileName));
                StringAssert.Contains("\"noteTruncated\":true", manifest);
            }
        }

        [Test]
        public void NullRequest_Throws()
        {
            Assert.Throws<ArgumentNullException>(() => FeedbackBundle.Create(null));
        }
    }
}
