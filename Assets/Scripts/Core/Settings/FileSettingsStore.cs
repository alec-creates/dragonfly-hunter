using System;
using System.IO;
using System.Text;
using System.Threading;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Writes <see cref="PlayerSettings.FileName"/> (or any path the menu passes) as UTF-8.
    /// The replace is done via a sibling temp file so a crash mid-write cannot leave a half document
    /// that the next launch would treat as corrupt and replace with defaults.
    /// Disk errors return <see cref="SettingsRead.Failed"/> or false. They do not throw.
    /// </summary>
    public sealed class FileSettingsStore : ISettingsStore
    {
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        // A virus scanner or cloud sync can hold the file for a moment at launch: 5 tries over 200 ms outlast that.
        private const int ReadTries = 5;
        private const int ReadRetryMilliseconds = 50;

        private readonly string path;

        public FileSettingsStore(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A settings file path is required.", nameof(path));
            this.path = path;
        }

        public string Path => path;

        public SettingsRead Read(out string json)
        {
            SettingsRead read = ReadOnce(out json);
            for (int i = 1; i < ReadTries && read == SettingsRead.Failed && !Directory.Exists(path); i++)
            {
                Thread.Sleep(ReadRetryMilliseconds);
                read = ReadOnce(out json);
            }
            return read;
        }

        private SettingsRead ReadOnce(out string json)
        {
            json = null;
            try
            {
                // A directory is not a document. Exists is false for folders, so check this before the missing-file path.
                if (Directory.Exists(path)) return SettingsRead.Failed;
                if (!File.Exists(path))
                {
                    // A replace that failed halfway leaves the only good copy in the temp file.
                    if (!File.Exists(TemporaryPath)) return SettingsRead.Missing;
                    File.Move(TemporaryPath, path);
                }
                json = Utf8.GetString(File.ReadAllBytes(path));
                return SettingsRead.Found;
            }
            catch (Exception)
            {
                // The menu must keep running when the file is locked, unreadable, or the path is illegal.
                json = null;
                return SettingsRead.Failed;
            }
        }

        public bool TrySave(string json)
        {
            if (string.IsNullOrEmpty(json)) return false;
            string temporary = TemporaryPath;
            bool written = false;
            try
            {
                string directory = System.IO.Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                File.WriteAllBytes(temporary, Utf8.GetBytes(json));
                written = true;
                if (File.Exists(path)) File.Replace(temporary, path, null);
                else File.Move(temporary, path);
                return true;
            }
            catch (Exception)
            {
                // A failed replace can have removed the old file already. The temp file is then the only good copy.
                if (written && !File.Exists(path)) return TryMoveIntoPlace(temporary);
                TryDelete(temporary);
                return false;
            }
        }

        private string TemporaryPath => path + ".tmp";

        private bool TryMoveIntoPlace(string temporary)
        {
            try
            {
                File.Move(temporary, path);
                return true;
            }
            catch (Exception)
            {
                // Kept: the next read moves it into place.
                return false;
            }
        }

        private static void TryDelete(string temporary)
        {
            try
            {
                if (File.Exists(temporary)) File.Delete(temporary);
            }
            catch (Exception)
            {
                // The failed save already reported false. A leftover temp file is the next launch's problem only if it is named .tmp.
            }
        }
    }
}
