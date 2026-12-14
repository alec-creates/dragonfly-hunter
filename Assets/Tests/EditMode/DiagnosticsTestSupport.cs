using System;
using System.IO;
using DragonflyHunter.Core;

namespace DragonflyHunter.Tests.EditMode
{
    public sealed class DiagnosticsTestSupport : IDisposable
    {
        private readonly ManualClock clock = new ManualClock();

        public DiagnosticsTestSupport()
        {
            Root = Path.Combine(Path.GetTempPath(), "dh-playtest-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Root);
        }

        public string Root { get; }
        public string Sessions => Path.Combine(Root, DiagnosticsLayout.SessionsFolderName);
        public string Streaming => Path.Combine(Root, "streaming");
        public IDiagnosticClock Clock => clock;

        public void Advance(TimeSpan by)
        {
            clock.UtcNow = clock.UtcNow.Add(by);
        }

        public void Dispose()
        {
            try
            {
                if (Directory.Exists(Root)) Directory.Delete(Root, true);
            }
            catch (Exception)
            {
                // The assertion already ran. A locked temp file should not hide it.
            }
        }

        private sealed class ManualClock : IDiagnosticClock
        {
            public DateTime UtcNow { get; set; } = new DateTime(2026, 12, 14, 5, 0, 0, DateTimeKind.Utc);
        }
    }
}
