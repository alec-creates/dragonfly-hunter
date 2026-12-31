using System.IO;
using DragonflyHunter.Core;
using UnityEditor;
using UnityEngine;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Editor access to playtest logs. Open shows <see cref="DiagnosticsLayout.LogsRoot"/> of
    /// <c>Application.persistentDataPath</c>. Summarize reads a chosen session folder, including one
    /// unzipped from a friend's bug report, and prints <see cref="PlaytestStats.Format"/>. Clear Save Data wipes the save.
    /// </summary>
    public static class DiagnosticsMenu
    {
        private const string MenuPath = "Dragonfly Hunter/Diagnostics/Open Logs Folder";

        private const string SummarizePath = "Dragonfly Hunter/Diagnostics/Summarize Logs Folder";

        private const string ClearSavePath = "Dragonfly Hunter/Diagnostics/Clear Save Data";

        [MenuItem(MenuPath, priority = 310)]
        private static void OpenLogsFolder()
        {
            string path = DiagnosticsLayout.LogsRoot(Application.persistentDataPath);
            Directory.CreateDirectory(path);
            EditorUtility.RevealInFinder(path);
        }

        [MenuItem(SummarizePath, priority = 311)]
        private static void SummarizeLogsFolder()
        {
            string logs = DiagnosticsLayout.LogsRoot(Application.persistentDataPath);
            Directory.CreateDirectory(logs);
            string start = DiagnosticsLayout.SessionsFolder(logs);
            if (!Directory.Exists(start)) start = logs;
            string folder = EditorUtility.OpenFolderPanel("Session logs", start, "");
            if (string.IsNullOrEmpty(folder)) return;
            PlaytestStats stats = PlaytestStats.Summarize(folder);
            Debug.Log("Dragonfly Hunter playtest\n" + stats.Format());
        }

        [MenuItem(ClearSavePath, priority = 312)]
        private static void ClearSaveData()
        {
            if (!EditorUtility.DisplayDialog("Clear save data?",
                    "This wipes the current lineage, genetic memory, best generation, discovered genes, and any pending recap. "
                    + "Backups of unreadable saves are kept.", "Clear", "Cancel"))
                return;

            if (Application.isPlaying && GameSession.Exists)
            {
                if (!GameSession.Instance.ResetAllProgress())
                {
                    Debug.LogWarning("Dragonfly Hunter: progress was reset for this session only. The save file was not changed.");
                    return;
                }
            }
            else
            {
                SaveSystem.Delete();
            }
            Debug.Log("Dragonfly Hunter: save data cleared.");
        }
    }
}
