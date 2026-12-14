using System;
using System.IO;
using System.Text;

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

        private readonly string path;

        public FileSettingsStore(string path)
        {
            if (string.IsNullOrWhiteSpace(path)) throw new ArgumentException("A settings file path is required.", nameof(path));
            this.path = path;
        }

        public string Path => path;

        public SettingsRead Read(out string json)
        {
            json = null;
            try
            {
                // A directory is not a document. Exists is false for folders, so check this before the missing-file path.
                if (Directory.Exists(path)) return SettingsRead.Failed;
                if (!File.Exists(path)) return SettingsRead.Missing;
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
            string temporary = null;
            try
            {
                string directory = System.IO.Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                temporary = path + ".tmp";
                File.WriteAllBytes(temporary, Utf8.GetBytes(json));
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

        private static void TryDelete(string temporary)
        {
            if (string.IsNullOrEmpty(temporary)) return;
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
