using UnityEditor;
using UnityEditor.SceneManagement;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Makes the Play button start from the Main Menu whichever scene is open, so the Editor plays the same
    /// launch flow a build does. Turn it off from the menu to play the open scene directly for sandbox testing.
    /// </summary>
    [InitializeOnLoad]
    public static class PlayFromMainMenu
    {
        private const string MenuPath = "Dragonfly Hunter/Play From Main Menu";
        private const string PrefKey = "DragonflyHunter.PlayFromMainMenu";

        static PlayFromMainMenu()
        {
            // The asset database is not ready while the domain reloads.
            EditorApplication.delayCall += Apply;
        }

        private static bool Enabled
        {
            get => EditorPrefs.GetBool(PrefKey, true);
            set => EditorPrefs.SetBool(PrefKey, value);
        }

        [MenuItem(MenuPath, priority = 102)]
        private static void Toggle()
        {
            Enabled = !Enabled;
            Apply();
        }

        [MenuItem(MenuPath, true)]
        private static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, Enabled);
            return true;
        }

        private static void Apply() => EditorSceneManager.playModeStartScene = Enabled ? FindMenuScene() : null;

        private static SceneAsset FindMenuScene()
        {
            var menu = AssetDatabase.LoadAssetAtPath<SceneAsset>(MainMenuSceneBuilder.ScenePath);
            if (menu != null) return menu;
            foreach (EditorBuildSettingsScene entry in EditorBuildSettings.scenes)
            {
                if (entry.enabled) return AssetDatabase.LoadAssetAtPath<SceneAsset>(entry.path);
            }
            return null;
        }
    }
}
