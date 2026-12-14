using System;
using System.Collections.Generic;
using System.IO;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Writes an uncompressed zip (store method) using only the base class library.
    /// The Editor assembly already has a <c>CompressionLevel</c> name clash with Unity, and a bug report
    /// is a handful of text files, so storing them beats taking a dependency on the compression assembly.
    /// </summary>
    internal static class ZipStore
    {
        private const uint LocalSignature = 0x04034b50;
        private const uint CentralSignature = 0x02014b50;
        private const uint EndSignature = 0x06054b50;
        private const int MaxEntries = 4096;
        private const long MaxEntryBytes = 8L * 1024L * 1024L;

        public static bool TryCreate(string zipPath, string rootDirectory, DateTime modifiedUtc)
        {
            if (string.IsNullOrWhiteSpace(zipPath) || string.IsNullOrWhiteSpace(rootDirectory)) return false;
            if (!Directory.Exists(rootDirectory)) return false;
            string temporary = zipPath + ".tmp";
            try
            {
                string[] files = Directory.GetFiles(rootDirectory, "*", SearchOption.AllDirectories);
                Array.Sort(files, StringComparer.Ordinal);
                if (files.Length > MaxEntries) return false;
                string root = Path.GetFullPath(rootDirectory);
                if (!root.EndsWith(Path.DirectorySeparatorChar.ToString(), StringComparison.Ordinal))
                    root += Path.DirectorySeparatorChar;

                var entries = new List<Entry>(files.Length);
                using (var stream = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
                {
                    for (int i = 0; i < files.Length; i++)
                    {
                        string full = Path.GetFullPath(files[i]);
                        if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;
                        string name = full.Substring(root.Length).Replace('\\', '/');
                        if (name.Length == 0 || name.IndexOf("..", StringComparison.Ordinal) >= 0) continue;
                        byte[] nameBytes = DiagnosticFiles.Utf8.GetBytes(name);
                        if (nameBytes.Length > ushort.MaxValue) return false;
                        var info = new FileInfo(full);
                        if (info.Length > MaxEntryBytes) return false;
                        byte[] data = File.ReadAllBytes(full);
                        uint crc = Crc32(data);
                        long offset = stream.Position;
                        WriteLocal(stream, nameBytes, crc, data.Length, modifiedUtc);
                        stream.Write(data, 0, data.Length);
                        entries.Add(new Entry(nameBytes, crc, data.Length, offset));
                    }

                    long central = stream.Position;
                    for (int i = 0; i < entries.Count; i++)
                        WriteCentral(stream, entries[i], modifiedUtc);
                    long centralSize = stream.Position - central;
                    WriteEnd(stream, entries.Count, centralSize, central);
                }

                if (File.Exists(zipPath)) File.Delete(zipPath);
                File.Move(temporary, zipPath);
                return true;
            }
            catch (Exception)
            {
                DiagnosticFiles.TryDelete(temporary);
                DiagnosticFiles.TryDelete(zipPath);
                return false;
            }
        }

        private static void WriteLocal(Stream stream, byte[] name, uint crc, int size, DateTime modifiedUtc)
        {
            DosStamp(modifiedUtc, out int time, out int date);
            WriteU32(stream, LocalSignature);
            WriteU16(stream, 20);
            WriteU16(stream, 0x0800);
            WriteU16(stream, 0);
            WriteU16(stream, time);
            WriteU16(stream, date);
            WriteU32(stream, crc);
            WriteU32(stream, (uint)size);
            WriteU32(stream, (uint)size);
            WriteU16(stream, name.Length);
            WriteU16(stream, 0);
            stream.Write(name, 0, name.Length);
        }

        private static void WriteCentral(Stream stream, Entry entry, DateTime modifiedUtc)
        {
            DosStamp(modifiedUtc, out int time, out int date);
            WriteU32(stream, CentralSignature);
            WriteU16(stream, 20);
            WriteU16(stream, 20);
            WriteU16(stream, 0x0800);
            WriteU16(stream, 0);
            WriteU16(stream, time);
            WriteU16(stream, date);
            WriteU32(stream, entry.Crc);
            WriteU32(stream, (uint)entry.Size);
            WriteU32(stream, (uint)entry.Size);
            WriteU16(stream, entry.Name.Length);
            WriteU16(stream, 0);
            WriteU16(stream, 0);
            WriteU16(stream, 0);
            WriteU16(stream, 0);
            WriteU32(stream, 0);
            WriteU32(stream, (uint)entry.Offset);
            stream.Write(entry.Name, 0, entry.Name.Length);
        }

        private static void WriteEnd(Stream stream, int count, long centralSize, long centralOffset)
        {
            WriteU32(stream, EndSignature);
            WriteU16(stream, 0);
            WriteU16(stream, 0);
            WriteU16(stream, count);
            WriteU16(stream, count);
            WriteU32(stream, (uint)centralSize);
            WriteU32(stream, (uint)centralOffset);
            WriteU16(stream, 0);
        }

        private static void DosStamp(DateTime utc, out int time, out int date)
        {
            DateTime stamp = utc;
            if (stamp.Year < 1980) stamp = new DateTime(1980, 1, 1, 0, 0, 0, DateTimeKind.Utc);
            if (stamp.Year > 2107) stamp = new DateTime(2107, 12, 31, 23, 59, 58, DateTimeKind.Utc);
            time = (stamp.Hour << 11) | (stamp.Minute << 5) | (stamp.Second / 2);
            date = ((stamp.Year - 1980) << 9) | (stamp.Month << 5) | stamp.Day;
        }

        private static void WriteU16(Stream stream, int value)
        {
            stream.WriteByte((byte)value);
            stream.WriteByte((byte)(value >> 8));
        }

        private static void WriteU32(Stream stream, uint value)
        {
            stream.WriteByte((byte)value);
            stream.WriteByte((byte)(value >> 8));
            stream.WriteByte((byte)(value >> 16));
            stream.WriteByte((byte)(value >> 24));
        }

        private static uint Crc32(byte[] data)
        {
            uint crc = 0xFFFFFFFFu;
            for (int i = 0; i < data.Length; i++)
            {
                crc ^= data[i];
                for (int bit = 0; bit < 8; bit++)
                {
                    uint mask = (crc & 1u) == 1u ? 0xEDB88320u : 0u;
                    crc = (crc >> 1) ^ mask;
                }
            }
            return crc ^ 0xFFFFFFFFu;
        }

        private readonly struct Entry
        {
            public readonly byte[] Name;
            public readonly uint Crc;
            public readonly int Size;
            public readonly long Offset;

            public Entry(byte[] name, uint crc, int size, long offset)
            {
                Name = name;
                Crc = crc;
                Size = size;
                Offset = offset;
            }
        }
    }
}
