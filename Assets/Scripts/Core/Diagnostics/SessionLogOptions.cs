using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Caps for one machine's session files. The oldest files go first when either cap is hit,
    /// and a single session file is not allowed to grow past <see cref="MaxSessionBytes"/>.
    /// </summary>
    public sealed class SessionLogOptions
    {
        public const int DefaultMaxSessions = 8;
        public const long DefaultMaxTotalBytes = 4L * 1024L * 1024L;
        public const long DefaultMaxSessionBytes = 512L * 1024L;

        public SessionLogOptions(string directory)
            : this(directory, DefaultMaxSessions, DefaultMaxTotalBytes, DefaultMaxSessionBytes)
        {
        }

        public SessionLogOptions(string directory, int maxSessions, long maxTotalBytes, long maxSessionBytes)
        {
            if (string.IsNullOrWhiteSpace(directory))
                throw new ArgumentException("A session directory is required.", nameof(directory));
            if (maxSessions < 1)
                throw new ArgumentOutOfRangeException(nameof(maxSessions), "At least one session file must be kept.");
            if (maxTotalBytes < 1)
                throw new ArgumentOutOfRangeException(nameof(maxTotalBytes), "The total cap must be positive.");
            if (maxSessionBytes < 1 || maxSessionBytes > maxTotalBytes)
                throw new ArgumentOutOfRangeException(nameof(maxSessionBytes), "A session file cannot be larger than the total cap.");

            DirectoryPath = directory;
            MaxSessions = maxSessions;
            MaxTotalBytes = maxTotalBytes;
            MaxSessionBytes = maxSessionBytes;
        }

        public string DirectoryPath { get; }
        public int MaxSessions { get; }
        public long MaxTotalBytes { get; }
        public long MaxSessionBytes { get; }
    }
}
