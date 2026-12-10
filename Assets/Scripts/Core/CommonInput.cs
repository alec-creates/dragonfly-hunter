using UnityEngine.InputSystem;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Buttons shared by every phase. Interact: E / gamepad Y (Triangle). Restart: R / Start.
    /// </summary>
    public static class CommonInput
    {
        public static bool InteractPressed =>
            (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame);

        public static bool InteractHeld =>
            (Keyboard.current != null && Keyboard.current.eKey.isPressed) ||
            (Gamepad.current != null && Gamepad.current.buttonNorth.isPressed);

        public static bool RestartPressed =>
            (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
    }
}
