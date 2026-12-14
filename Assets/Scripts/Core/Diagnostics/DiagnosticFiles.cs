using System;
using System.IO;
using System.Text;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Small file helpers shared by the diagnostics types. Disk errors return a status instead of escaping
    /// into gameplay. Writes land in a sibling temp file first, same idea as the settings store.
    /// </summary>
    internal static class DiagnosticFiles
    {
        public static readonly UTF8Encoding Utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        public enum Status
        {
            Found,
            Missing,
            Failed,
        }

        public static Status TryRead(string path, int maxBytes, out string text)
        {
            text = null;
            if (maxBytes < 1) return Status.Failed;
            try
            {
                if (string.IsNullOrWhiteSpace(path) || Directory.Exists(path) || !File.Exists(path))
                    return Status.Missing;
                long length = new FileInfo(path).Length;
                if (length > maxBytes) return Status.Failed;
                text = Utf8.GetString(File.ReadAllBytes(path));
                return Status.Found;
            }
            catch (Exception)
            {
                text = null;
                return Status.Failed;
            }
        }

        public static bool TryReplace(string path, string text)
        {
            if (string.IsNullOrWhiteSpace(path)) return false;
            string temporary = null;
            try
            {
                string directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                temporary = path + ".tmp";
                File.WriteAllBytes(temporary, Utf8.GetBytes(text ?? ""));
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
                return true;
            }
            catch (Exception)
            {
                TryDelete(temporary);
                return false;
            }
        }

        public static bool TryCopy(string source, string destination)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(source) || string.IsNullOrWhiteSpace(destination)) return false;
                if (!File.Exists(source) || Directory.Exists(source)) return false;
                string directory = Path.GetDirectoryName(destination);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                using (var input = new FileStream(source, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var output = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.Read))
                {
                    input.CopyTo(output);
                }
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>
        /// One line, or null when the line was longer than <paramref name="maxChars"/> and was discarded.
        /// Returns false only at end of stream. A too-long line still returns true so the caller can count it.
        /// </summary>
        public static bool TryReadBoundedLine(TextReader reader, int maxChars, out string line, out bool tooLong)
        {
            line = null;
            tooLong = false;
            if (reader == null) return false;
            var builder = new StringBuilder();
            bool any = false;
            while (true)
            {
                int next = reader.Read();
                if (next < 0)
                {
                    if (!any) return false;
                    line = tooLong ? null : builder.ToString();
                    return true;
                }
                any = true;
                if (next == '\n')
                {
                    line = tooLong ? null : builder.ToString();
                    return true;
                }
                if (next == '\r') continue;
                if (tooLong) continue;
                if (builder.Length >= maxChars)
                {
                    tooLong = true;
                    builder.Length = 0;
                    continue;
                }
                builder.Append((char)next);
            }
        }

        public static void TryDelete(string path)
        {
            if (string.IsNullOrEmpty(path)) return;
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception)
            {
                // A leftover temp file is worse than a thrown exception on the playtest path.
            }
        }
    }
}
