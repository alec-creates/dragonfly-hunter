using DragonflyHunter.Core;
using UnityEditor;

namespace DragonflyHunter.EditorTools
{
    /// <summary>Checkable menu item that turns <see cref="QuickTest"/> on and off.</summary>
    public static class QuickTestMenu
    {
        private const string MenuPath = "Dragonfly Hunter/Quick Test Mode";

        [MenuItem(MenuPath, priority = 100)]
        private static void Toggle()
        {
            EditorPrefs.SetBool(QuickTest.PrefsKey, !QuickTest.Enabled);
        }

        [MenuItem(MenuPath, true)]
        private static bool ToggleValidate()
        {
            Menu.SetChecked(MenuPath, QuickTest.Enabled);
            return true;
        }
    }
}
