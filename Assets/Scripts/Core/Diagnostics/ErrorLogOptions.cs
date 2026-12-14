using System;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Caps for the deduped error file. Repeated messages increment a count instead of growing a new line.
    /// Message and stack are truncated before they become the dedupe key, so a huge stack still collapses.
    /// </summary>
    public sealed class ErrorLogOptions
    {
        public const int DefaultMaxEntries = 80;
        public const long DefaultMaxBytes = 128L * 1024L;
        public const int DefaultMaxMessageChars = 400;
        public const int DefaultMaxStackChars = 1200;

        public ErrorLogOptions(string filePath)
            : this(filePath, DefaultMaxEntries, DefaultMaxBytes)
        {
        }

        public ErrorLogOptions(string filePath, int maxEntries, long maxBytes)
            : this(filePath, maxEntries, maxBytes, DefaultMaxMessageChars, DefaultMaxStackChars)
        {
        }

        public ErrorLogOptions(string filePath, int maxEntries, long maxBytes, int maxMessageChars, int maxStackChars)
        {
            if (string.IsNullOrWhiteSpace(filePath))
                throw new ArgumentException("An error log path is required.", nameof(filePath));
            if (maxEntries < 1)
                throw new ArgumentOutOfRangeException(nameof(maxEntries), "At least one unique error must fit.");
            if (maxBytes < 1)
                throw new ArgumentOutOfRangeException(nameof(maxBytes), "The error file cap must be positive.");
            if (maxMessageChars < 1)
                throw new ArgumentOutOfRangeException(nameof(maxMessageChars));
            if (maxStackChars < 0)
                throw new ArgumentOutOfRangeException(nameof(maxStackChars));

            FilePath = filePath;
            MaxEntries = maxEntries;
            MaxBytes = maxBytes;
            MaxMessageChars = maxMessageChars;
            MaxStackChars = maxStackChars;
        }

        public string FilePath { get; }
        public int MaxEntries { get; }
        public long MaxBytes { get; }
        public int MaxMessageChars { get; }
        public int MaxStackChars { get; }
    }
}
