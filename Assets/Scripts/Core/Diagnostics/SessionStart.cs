using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// What <see cref="SessionLog.Begin"/> needs and cannot look up itself.
    /// <see cref="StreamingAssetsDirectory"/> is <c>Application.streamingAssetsPath</c> in a player build.
    /// An empty directory, or a missing <c>build-info.json</c>, still starts the session.
    /// </summary>
    public sealed class SessionStart
    {
        public SessionStart(SessionRole role, string streamingAssetsDirectory)
        {
            if (!Enum.IsDefined(typeof(SessionRole), role))
                throw new ArgumentOutOfRangeException(nameof(role), "Unknown session role.");
            Role = role;
            StreamingAssetsDirectory = streamingAssetsDirectory ?? "";
        }

        public SessionRole Role { get; }
        public string StreamingAssetsDirectory { get; }
    }
}
