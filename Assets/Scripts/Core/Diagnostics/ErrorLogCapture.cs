using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Deduped error file. The same message and stack increment <c>count</c> instead of appending again.
    /// New unique lines stop once the entry cap or the byte cap is full; repeats of a line already stored still count.
    /// Safe to call from the log callback. It locks, and it must not be fed every info line.
    /// </summary>
    public sealed class ErrorLogCapture : IErrorLog
    {
        private const string HeaderKind = "header";
        private const string EntryKind = "entry";

        private readonly ErrorLogOptions options;
        private readonly IDiagnosticClock clock;
        private readonly object sync = new object();
        private readonly List<Entry> entries = new List<Entry>();
        private readonly Dictionary<string, Entry> byKey = new Dictionary<string, Entry>(StringComparer.Ordinal);
        private readonly StringBuilder buffer = new StringBuilder(1024);

        private int dropped;
        private bool writesEnabled = true;
        private bool lastWriteSucceeded = true;

        public ErrorLogCapture(ErrorLogOptions options, IDiagnosticClock clock)
        {
            if (options == null) throw new ArgumentNullException(nameof(options));
            if (clock == null) throw new ArgumentNullException(nameof(clock));
            this.options = options;
            this.clock = clock;
            Load();
        }

        public string FilePath => options.FilePath;
        public int UniqueCount { get { lock (sync) return entries.Count; } }
        public int DroppedCount { get { lock (sync) return dropped; } }
        public bool LastWriteSucceeded { get { lock (sync) return lastWriteSucceeded; } }

        public bool Record(DiagnosticLogSeverity severity, string message, string stackTrace)
        {
            lock (sync)
            {
                if (!Enum.IsDefined(typeof(DiagnosticLogSeverity), severity)) return false;
                if (string.IsNullOrWhiteSpace(message)) return false;
                string keptMessage = Truncate(message, options.MaxMessageChars);
                string keptStack = Truncate(stackTrace, options.MaxStackChars);
                if (keptMessage.Length == 0) return false;

                string key = severity.ToString() + "\n" + keptMessage + "\n" + keptStack;
                string now = Timestamp(Now());
                Entry existing;
                if (byKey.TryGetValue(key, out existing))
                {
                    if (existing.Count < int.MaxValue) existing.Count++;
                    existing.LastUtc = now;
                    lastWriteSucceeded = WriteFile();
                    return true;
                }

                if (entries.Count >= options.MaxEntries)
                {
                    dropped++;
                    lastWriteSucceeded = WriteFile();
                    return false;
                }

                var added = new Entry
                {
                    Severity = severity,
                    Message = keptMessage,
                    Stack = keptStack,
                    Count = 1,
                    FirstUtc = now,
                    LastUtc = now,
                };
                entries.Add(added);
                byKey[key] = added;
                if (ByteLength(Serialize()) > options.MaxBytes)
                {
                    entries.RemoveAt(entries.Count - 1);
                    byKey.Remove(key);
                    dropped++;
                    lastWriteSucceeded = WriteFile();
                    return false;
                }

                lastWriteSucceeded = WriteFile();
                return true;
            }
        }

        public int CountOf(DiagnosticLogSeverity severity, string message, string stackTrace)
        {
            lock (sync)
            {
                string key = severity.ToString() + "\n" + Truncate(message, options.MaxMessageChars) + "\n" + Truncate(stackTrace, options.MaxStackChars);
                Entry existing;
                if (!byKey.TryGetValue(key, out existing)) return 0;
                return existing.Count;
            }
        }

        public bool Flush()
        {
            lock (sync)
            {
                lastWriteSucceeded = WriteFile();
                return lastWriteSucceeded;
            }
        }

        private void Load()
        {
            DiagnosticFiles.Status status = DiagnosticFiles.TryRead(options.FilePath, (int)Math.Min(options.MaxBytes, int.MaxValue), out string text);
            if (status == DiagnosticFiles.Status.Missing) return;
            if (status != DiagnosticFiles.Status.Found)
            {
                writesEnabled = TryQuarantine();
                lastWriteSucceeded = writesEnabled;
                return;
            }

            using (var reader = new StringReader(text))
            {
                string line;
                bool tooLong;
                while (DiagnosticFiles.TryReadBoundedLine(reader, DiagnosticJson.MaxChars, out line, out tooLong))
                {
                    if (tooLong || string.IsNullOrEmpty(line)) continue;
                    if (!DiagnosticJson.TryParse(line, out DiagnosticJson.Document document)) continue;
                    if (!document.TryGetString("kind", out string kind)) continue;
                    if (kind == HeaderKind)
                    {
                        if (document.TryGetInt("dropped", out int stored) && stored > dropped) dropped = stored;
                        continue;
                    }
                    if (kind != EntryKind) continue;
                    if (!document.TryGetString("severity", out string severityName)) continue;
                    DiagnosticLogSeverity severity;
                    if (!Enum.TryParse(severityName, false, out severity) || !Enum.IsDefined(typeof(DiagnosticLogSeverity), severity))
                        continue;
                    if (!document.TryGetString("message", out string message) || message.Length == 0) continue;
                    document.TryGetString("stack", out string stack);
                    int count = 1;
                    if (document.TryGetInt("count", out int storedCount) && storedCount > 0) count = storedCount;
                    document.TryGetString("firstUtc", out string firstUtc);
                    document.TryGetString("lastUtc", out string lastUtc);
                    AcceptLoaded(severity, message, stack ?? "", count, firstUtc ?? "", lastUtc ?? "");
                }
            }
        }

        private void AcceptLoaded(DiagnosticLogSeverity severity, string message, string stack, int count, string firstUtc, string lastUtc)
        {
            string key = severity.ToString() + "\n" + message + "\n" + stack;
            Entry existing;
            if (byKey.TryGetValue(key, out existing))
            {
                long sum = (long)existing.Count + count;
                existing.Count = sum > int.MaxValue ? int.MaxValue : (int)sum;
                if (lastUtc.Length > 0) existing.LastUtc = lastUtc;
                return;
            }
            if (entries.Count >= options.MaxEntries)
            {
                dropped++;
                return;
            }
            var entry = new Entry
            {
                Severity = severity,
                Message = message,
                Stack = stack,
                Count = count,
                FirstUtc = firstUtc,
                LastUtc = lastUtc.Length > 0 ? lastUtc : firstUtc,
            };
            entries.Add(entry);
            byKey[key] = entry;
        }

        private bool TryQuarantine()
        {
            try
            {
                if (!File.Exists(options.FilePath)) return true;
                string backup = options.FilePath + ".bak";
                DiagnosticFiles.TryDelete(backup);
                File.Move(options.FilePath, backup);
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        private bool WriteFile()
        {
            if (!writesEnabled) return false;
            return DiagnosticFiles.TryReplace(options.FilePath, Serialize());
        }

        private string Serialize()
        {
            buffer.Length = 0;
            DiagnosticJson.Begin(buffer);
            DiagnosticJson.AddString(buffer, "kind", HeaderKind);
            DiagnosticJson.AddInt(buffer, "schema", 1);
            DiagnosticJson.AddInt(buffer, "dropped", dropped);
            buffer.Append('}');
            buffer.Append('\n');
            for (int i = 0; i < entries.Count; i++)
            {
                Entry entry = entries[i];
                buffer.Append('{');
                DiagnosticJson.AddString(buffer, "kind", EntryKind);
                DiagnosticJson.AddString(buffer, "severity", entry.Severity.ToString());
                DiagnosticJson.AddString(buffer, "message", entry.Message);
                DiagnosticJson.AddString(buffer, "stack", entry.Stack);
                DiagnosticJson.AddInt(buffer, "count", entry.Count);
                DiagnosticJson.AddString(buffer, "firstUtc", entry.FirstUtc);
                DiagnosticJson.AddString(buffer, "lastUtc", entry.LastUtc);
                buffer.Append('}');
                buffer.Append('\n');
            }
            return buffer.ToString();
        }

        private long ByteLength(string text) => DiagnosticFiles.Utf8.GetByteCount(text ?? "");

        private DateTime Now()
        {
            DateTime now = clock.UtcNow;
            if (now.Kind == DateTimeKind.Local) return now.ToUniversalTime();
            if (now.Kind == DateTimeKind.Unspecified) return DateTime.SpecifyKind(now, DateTimeKind.Utc);
            return now;
        }

        private static string Timestamp(DateTime utc) =>
            utc.ToString("yyyy-MM-dd'T'HH:mm:ss.fff'Z'", CultureInfo.InvariantCulture);

        private static string Truncate(string value, int max)
        {
            if (string.IsNullOrEmpty(value) || max < 1) return "";
            if (value.Length <= max) return value;
            if (max <= 3) return value.Substring(0, max);
            return value.Substring(0, max - 3) + "...";
        }

        private sealed class Entry
        {
            public DiagnosticLogSeverity Severity;
            public string Message;
            public string Stack;
            public int Count;
            public string FirstUtc;
            public string LastUtc;
        }
    }
}
