using System.IO;
using System.Threading;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class ErrorLogCaptureTests
    {
        [Test]
        public void RepeatsCollapse_AndADifferentStackDoesNot()
        {
            using (var fx = new DiagnosticsTestSupport())
            {
                string path = Path.Combine(fx.Root, DiagnosticsLayout.ErrorsFileName);
                var log = new ErrorLogCapture(new ErrorLogOptions(path), fx.Clock);
                Assert.IsTrue(log.Record(DiagnosticLogSeverity.Exception, "NullRef", "at Hatch"));
                Assert.IsTrue(log.Record(DiagnosticLogSeverity.Exception, "NullRef", "at Hatch"));
                Assert.IsTrue(log.Record(DiagnosticLogSeverity.Exception, "NullRef", "at Bite"));
                Assert.AreEqual(2, log.UniqueCount);
                Assert.AreEqual(2, log.CountOf(DiagnosticLogSeverity.Exception, "NullRef", "at Hatch"));
                Assert.AreEqual(1, log.CountOf(DiagnosticLogSeverity.Exception, "NullRef", "at Bite"));
                Assert.IsTrue(log.LastWriteSucceeded);

                string[] lines = File.ReadAllLines(path);
                Assert.AreEqual(3, lines.Length);
                StringAssert.Contains("\"count\":2", lines[1]);

                var reloaded = new ErrorLogCapture(new ErrorLogOptions(path), fx.Clock);
                Assert.AreEqual(2, reloaded.CountOf(DiagnosticLogSeverity.Exception, "NullRef", "at Hatch"));
                Assert.AreEqual(2, reloaded.UniqueCount);
            }
        }

        [Test]
        public void QuotesAndNewlines_RoundTripInASingleLine()
        {
            using (var fx = new DiagnosticsTestSupport())
            {
                string path = Path.Combine(fx.Root, DiagnosticsLayout.ErrorsFileName);
                var log = new ErrorLogCapture(new ErrorLogOptions(path), fx.Clock);
                const string message = "bad \"json\"\nnext";
                Assert.IsTrue(log.Record(DiagnosticLogSeverity.Error, message, "stack\\path"));
                string[] lines = File.ReadAllLines(path);
                Assert.AreEqual(2, lines.Length);
                StringAssert.Contains("\\\"", lines[1]);

                var reloaded = new ErrorLogCapture(new ErrorLogOptions(path), fx.Clock);
                Assert.AreEqual(1, reloaded.CountOf(DiagnosticLogSeverity.Error, message, "stack\\path"));
            }
        }

        [Test]
        public void Caps_DropNewUniques_ButKeepCountingOnesAlreadyStored()
        {
            using (var fx = new DiagnosticsTestSupport())
            {
                string path = Path.Combine(fx.Root, DiagnosticsLayout.ErrorsFileName);
                var options = new ErrorLogOptions(path, 2, ErrorLogOptions.DefaultMaxBytes);
                var log = new ErrorLogCapture(options, fx.Clock);
                Assert.IsTrue(log.Record(DiagnosticLogSeverity.Error, "one", "a"));
                Assert.IsTrue(log.Record(DiagnosticLogSeverity.Error, "two", "b"));
                Assert.IsFalse(log.Record(DiagnosticLogSeverity.Error, "three", "c"));
                Assert.AreEqual(1, log.DroppedCount);
                Assert.IsTrue(log.Record(DiagnosticLogSeverity.Error, "one", "a"));
                Assert.AreEqual(2, log.CountOf(DiagnosticLogSeverity.Error, "one", "a"));
                Assert.AreEqual(0, log.CountOf(DiagnosticLogSeverity.Error, "three", "c"));
                Assert.AreEqual(2, log.UniqueCount);
            }
        }

        [Test]
        public void ByteCap_RefusesASecondUniqueThatWouldNotFit()
        {
            using (var fx = new DiagnosticsTestSupport())
            {
                string path = Path.Combine(fx.Root, DiagnosticsLayout.ErrorsFileName);
                var log = new ErrorLogCapture(new ErrorLogOptions(path, 10, 220), fx.Clock);
                Assert.IsTrue(log.Record(DiagnosticLogSeverity.Assert, "short", "s"));
                long afterFirst = new FileInfo(path).Length;
                Assert.LessOrEqual(afterFirst, 220);
                Assert.IsFalse(log.Record(DiagnosticLogSeverity.Assert, "another distinct failure", "other stack"));
                Assert.AreEqual(1, log.UniqueCount);
                Assert.AreEqual(1, log.DroppedCount);
                Assert.LessOrEqual(new FileInfo(path).Length, 220);
            }
        }

        [Test]
        public void Truncation_CollapsesMessagesThatDifferOnlyPastTheCap()
        {
            using (var fx = new DiagnosticsTestSupport())
            {
                string path = Path.Combine(fx.Root, DiagnosticsLayout.ErrorsFileName);
                var log = new ErrorLogCapture(new ErrorLogOptions(path), fx.Clock);
                string prefix = new string('a', 400);
                Assert.IsTrue(log.Record(DiagnosticLogSeverity.Error, prefix + "XXX", ""));
                Assert.IsTrue(log.Record(DiagnosticLogSeverity.Error, prefix + "YYY", ""));
                Assert.AreEqual(1, log.UniqueCount);
                Assert.AreEqual(2, log.CountOf(DiagnosticLogSeverity.Error, prefix + "ZZZ", ""));
            }
        }

        [Test]
        public void BlankMessagesAndUnknownSeverities_AreIgnored()
        {
            using (var fx = new DiagnosticsTestSupport())
            {
                string path = Path.Combine(fx.Root, DiagnosticsLayout.ErrorsFileName);
                var log = new ErrorLogCapture(new ErrorLogOptions(path), fx.Clock);
                Assert.IsFalse(log.Record(DiagnosticLogSeverity.Error, "  ", "stack"));
                Assert.IsFalse(log.Record((DiagnosticLogSeverity)99, "real", "stack"));
                Assert.AreEqual(0, log.UniqueCount);
                Assert.IsFalse(File.Exists(path));
            }
        }

        [Test]
        public void ADirectoryAtTheLogPath_IsNotReplaced()
        {
            using (var fx = new DiagnosticsTestSupport())
            {
                string path = Path.Combine(fx.Root, DiagnosticsLayout.ErrorsFileName);
                Directory.CreateDirectory(path);
                var log = new ErrorLogCapture(new ErrorLogOptions(path), fx.Clock);
                Assert.IsTrue(log.Record(DiagnosticLogSeverity.Error, "still counted", "stack"));
                Assert.IsFalse(log.LastWriteSucceeded);
                Assert.IsTrue(Directory.Exists(path));
            }
        }

        [Test]
        public void ConcurrentRepeats_StayOnOneEntry()
        {
            using (var fx = new DiagnosticsTestSupport())
            {
                string path = Path.Combine(fx.Root, DiagnosticsLayout.ErrorsFileName);
                var log = new ErrorLogCapture(new ErrorLogOptions(path), fx.Clock);
                int failures = 0;
                ThreadStart work = () =>
                {
                    for (int i = 0; i < 40; i++)
                    {
                        if (!log.Record(DiagnosticLogSeverity.Exception, "race", "same"))
                            Interlocked.Increment(ref failures);
                    }
                };
                var first = new Thread(work);
                var second = new Thread(work);
                first.Start();
                second.Start();
                first.Join();
                second.Join();
                Assert.AreEqual(0, failures);
                Assert.AreEqual(1, log.UniqueCount);
                Assert.AreEqual(80, log.CountOf(DiagnosticLogSeverity.Exception, "race", "same"));
            }
        }
    }
}
