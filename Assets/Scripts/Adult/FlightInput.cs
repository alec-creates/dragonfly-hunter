using UnityEngine;
using UnityEngine.InputSystem;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Reads adult dragonfly controls from keyboard, mouse and gamepad (Input System package).
    ///
    /// Keyboard/mouse: mouse to look, WASD to fly forward/back and strafe, Space to climb, Ctrl or C to drop,
    /// Shift to dart, Esc to free the cursor.
    /// Gamepad: right stick to look, left stick to fly, RB climb, LB drop, A/Cross or RT to dart.
    /// Interact (lay eggs) and restart live in <see cref="DragonflyHunter.Core.CommonInput"/>.
    /// </summary>
    public static class FlightInput
    {
        /// <summary>x = strafe, y = forward. Clamped to length 1.</summary>
        public static Vector2 Move
        {
            get
            {
                Vector2 move = Vector2.zero;
                Keyboard k = Keyboard.current;
                if (k != null)
                {
                    if (k.wKey.isPressed) move.y += 1f;
                    if (k.sKey.isPressed) move.y -= 1f;
                    if (k.dKey.isPressed) move.x += 1f;
                    if (k.aKey.isPressed) move.x -= 1f;
                }
                Gamepad g = Gamepad.current;
                if (g != null) move += g.leftStick.ReadValue();
                return Vector2.ClampMagnitude(move, 1f);
            }
        }

        /// <summary>-1 to 1: climb or drop.</summary>
        public static float Vertical
        {
            get
            {
                float v = 0f;
                Keyboard k = Keyboard.current;
                if (k != null)
                {
                    if (k.spaceKey.isPressed) v += 1f;
                    if (k.leftCtrlKey.isPressed || k.cKey.isPressed) v -= 1f;
                }
                Gamepad g = Gamepad.current;
                if (g != null)
                {
                    if (g.rightShoulder.isPressed) v += 1f;
                    if (g.leftShoulder.isPressed) v -= 1f;
                }
                return Mathf.Clamp(v, -1f, 1f);
            }
        }

        /// <summary>Mouse movement this frame, in pixels. Only read while the cursor is locked.</summary>
        public static Vector2 MouseLookDelta =>
            Mouse.current != null && Cursor.lockState == CursorLockMode.Locked
                ? Mouse.current.delta.ReadValue()
                : Vector2.zero;

        /// <summary>Right stick, -1 to 1 on each axis.</summary>
        public static Vector2 StickLook => Gamepad.current != null ? Gamepad.current.rightStick.ReadValue() : Vector2.zero;

        public static bool DartPressed =>
            (Keyboard.current != null && Keyboard.current.leftShiftKey.wasPressedThisFrame) ||
            (Gamepad.current != null && (Gamepad.current.buttonSouth.wasPressedThisFrame || Gamepad.current.rightTrigger.wasPressedThisFrame));


        /// <summary>Bite another bug: left click while flying (cursor locked), F, or the gamepad's west button.</summary>
        public static bool BitePressed =>
            (Mouse.current != null && Cursor.lockState == CursorLockMode.Locked && Mouse.current.leftButton.wasPressedThisFrame) ||
            (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame);

        /// <summary>Fleeing: the dart / flutter button held down. Drains flee stamina while held.</summary>
        public static bool FleeHeld =>
            (Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed) ||
            (Gamepad.current != null && (Gamepad.current.buttonSouth.isPressed || Gamepad.current.rightTrigger.isPressed));

        public static bool ReleaseCursorPressed => Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;

        public static bool ClickPressed => Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
    }
}
