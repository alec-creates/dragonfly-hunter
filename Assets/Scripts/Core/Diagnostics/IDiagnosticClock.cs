using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// UTC time for log lines. Production uses <see cref="UtcClock"/>. Tests pass a clock they can advance
    /// so file names and timestamps stay deterministic.
    /// </summary>
    public interface IDiagnosticClock
    {
        DateTime UtcNow { get; }
    }
}
