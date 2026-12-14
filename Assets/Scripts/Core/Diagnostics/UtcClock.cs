using System;

namespace DragonflyHunter.Core
{
    /// <summary>The machine clock, in UTC. The only production clock; tests should not use it.</summary>
    public sealed class UtcClock : IDiagnosticClock
    {
        public DateTime UtcNow => DateTime.UtcNow;
    }
}
