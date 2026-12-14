using DragonflyHunter.Core;
using UnityEditor;

namespace DragonflyHunter.EditorTools
{
    /// <summary>
    /// Checkable menu item that turns <see cref="QuickTest"/> on and off.
    /// EditorPrefs stays here: <see cref="QuickTest"/> lives in an assembly that cannot reference UnityEditor.
    /// </summary>
    [InitializeOnLoad]
    public static class QuickTestMenu
    {
        private const string MenuPath = "Dragonfly Hunter/Quick Test Mode";

        static QuickTestMenu()
        {
            QuickTest.SetEditorEnabled(EditorPrefs.GetBool(QuickTest.PrefsKey, false));
        }

        [MenuItem(MenuPath, priority = 100)]
        private static void Toggle()
        {
            bool enabled = !EditorPrefs.GetBool(QuickTest.PrefsKey, false);
            EditorPrefs.SetBool(QuickTest.PrefsKey, enabled);
            QuickTest.SetEditorEnabled(enabled);
        }

        [MenuItem(MenuPath, true)]
        private static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, QuickTest.Enabled);
            return true;
        }
    }
}
