using UnityEngine;
using UnityEngine.InputSystem;

namespace DragonflyHunter.Nymph
{
    /// <summary>
    /// Reads nymph controls straight from keyboard, mouse and gamepad (Input System package).
    /// Kept in one place so it is easy to swap for an Input Actions asset later.
    ///
    /// Keyboard/mouse: WASD or arrows to swim, Shift to dash, Space or left click to strike, R to restart.
    /// Gamepad: left stick to swim, B/Circle to dash, A/Cross to strike, Start to restart.
    /// </summary>
    public static class NymphInput
    {
        public static Vector2 Move
        {
            get
            {
                Vector2 move = Vector2.zero;

                Keyboard k = Keyboard.current;
                if (k != null)
                {
                    if (k.wKey.isPressed || k.upArrowKey.isPressed) move.y += 1f;
                    if (k.sKey.isPressed || k.downArrowKey.isPressed) move.y -= 1f;
                    if (k.dKey.isPressed || k.rightArrowKey.isPressed) move.x += 1f;
                    if (k.aKey.isPressed || k.leftArrowKey.isPressed) move.x -= 1f;
                }

                Gamepad g = Gamepad.current;
                if (g != null) move += g.leftStick.ReadValue();

                return Vector2.ClampMagnitude(move, 1f);
            }
        }

        public static bool DashPressed =>
            (Keyboard.current != null && Keyboard.current.leftShiftKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);

        public static bool StrikePressed =>
            (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) ||
            (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame);

        public static bool RestartPressed =>
            (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.startButton.wasPressedThisFrame);
    }
}
