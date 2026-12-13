using DragonflyHunter.Core;
using UnityEditor;
using UnityEngine;

namespace DragonflyHunter.EditorTools
{
    /// <summary>Editor menu to wipe the saved lineage and genetic memory, for testing from scratch.</summary>
    public static class SaveDataMenu
    {
        [MenuItem("Dragonfly Hunter/Delete Save Data", priority = 101)]
        private static void DeleteSave()
        {
            if (!EditorUtility.DisplayDialog("Delete save data?",
                    "This wipes the current lineage, genetic memory, best generation, and discovered genes.", "Delete", "Cancel"))
                return;

            if (Application.isPlaying && GameSession.Exists) GameSession.Instance.ResetAllProgress();
            else SaveSystem.Delete();
            Debug.Log("Dragonfly Hunter: save data deleted.");
        }
    }
}
