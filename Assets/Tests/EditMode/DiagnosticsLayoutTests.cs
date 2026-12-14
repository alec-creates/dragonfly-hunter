using System;
using System.IO;
using DragonflyHunter.Core;
using NUnit.Framework;

namespace DragonflyHunter.Tests.EditMode
{
    public class DiagnosticsLayoutTests
    {
        [Test]
        public void Paths_StayUnderTheInjectedRoot()
        {
            string logs = DiagnosticsLayout.LogsRoot(Path.Combine("saves", "player"));
            Assert.AreEqual(
                Path.Combine(Path.Combine("saves", "player"), DiagnosticsLayout.ProductFolderName, DiagnosticsLayout.DiagnosticsFolderName),
                logs);
            Assert.AreEqual(Path.Combine(logs, DiagnosticsLayout.SessionsFolderName), DiagnosticsLayout.SessionsFolder(logs));
            Assert.AreEqual(Path.Combine(logs, DiagnosticsLayout.ErrorsFileName), DiagnosticsLayout.ErrorsFile(logs));
            Assert.AreEqual(Path.Combine(logs, DiagnosticsLayout.FeedbackFolderName), DiagnosticsLayout.FeedbackFolder(logs));
            Assert.AreEqual(
                Path.Combine("StreamingAssets", DiagnosticsLayout.BuildInfoFileName),
                DiagnosticsLayout.BuildInfoFile("StreamingAssets"));
            Assert.AreEqual("", DiagnosticsLayout.BuildInfoFile("  "));
        }

        [Test]
        public void ABlankPersistentPath_Throws()
        {
            Assert.Throws<ArgumentException>(() => DiagnosticsLayout.LogsRoot(" "));
            Assert.Throws<ArgumentException>(() => new SessionLogOptions(" "));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SessionLogOptions("logs", 0, 10, 10));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SessionLogOptions("logs", 2, 10, 11));
            Assert.Throws<ArgumentOutOfRangeException>(() => new SessionStart((SessionRole)40, ""));
        }

        [Test]
        public void UtcClock_ReportsUniversalTime()
        {
            Assert.AreEqual(DateTimeKind.Utc, new UtcClock().UtcNow.Kind);
        }
    }
}
