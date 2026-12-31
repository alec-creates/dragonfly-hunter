using System;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>Keeps a copy of a save file this build cannot use, so replacing it never destroys the player's data.</summary>
    public static class SaveFileBackup
    {
        /// <summary>
        /// Copies <paramref name="path"/> beside itself as <c>name.corrupt-*.json</c>. False when no copy was made: the caller
        /// must then leave the file alone.
        /// </summary>
        public static bool TryCopyAside(string path)
        {
            try
            {
                string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
                string name = $"{Path.GetFileNameWithoutExtension(path)}.corrupt-{stamp}{Path.GetExtension(path)}";
                File.Copy(path, Path.Combine(Path.GetDirectoryName(path), name), true);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning($"Dragonfly Hunter: couldn't back up {Path.GetFileName(path)}. {e.Message}");
                return false;
            }
        }
    }
}
