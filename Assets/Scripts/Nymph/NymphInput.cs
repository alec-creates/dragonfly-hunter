using UnityEngine;
using UnityEngine.InputSystem;

namespace DragonflyHunter.Nymph
{
    /// <summary>
    /// Reads nymph controls straight from keyboard, mouse and gamepad (Input System package).
    /// Kept in one place so it is easy to swap for an Input Actions asset later.
    ///
    /// Keyboard/mouse: W/A/S/D (or the arrows) move relative to the camera, mouse (cursor locked, or right button held)
    /// or Q / E orbit the camera, Shift to dash, Space or left click to strike.
    /// Gamepad: left stick to move, right stick to orbit, B/Circle to dash, A/Cross to strike.
    /// Interact (molt) and restart live in <see cref="DragonflyHunter.Core.CommonInput"/>.
    /// </summary>
    public static class NymphInput
    {
        /// <summary>True while a menu (the pause menu) is open: every juvenile control reads as idle.</summary>
        public static bool Suppressed { get; set; }

        // Domain reload is off in this project, so statics outlive a play session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Suppressed = false;

        public static Vector2 Move
        {
            get
            {
                Vector2 move = Vector2.zero;
                if (Suppressed) return move;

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

        /// <summary>Q / E (and the right stick's x) as -1..1: which way to orbit the juvenile camera.</summary>
        public static float OrbitAxis
        {
            get
            {
                if (Suppressed) return 0f;
                float axis = 0f;
                Keyboard k = Keyboard.current;
                if (k != null)
                {
                    if (k.eKey.isPressed) axis += 1f;
                    if (k.qKey.isPressed) axis -= 1f;
                }
                Gamepad g = Gamepad.current;
                if (g != null) axis += g.rightStick.ReadValue().x;
                return Mathf.Clamp(axis, -1f, 1f);
            }
        }

        /// <summary>Horizontal mouse movement this frame, in pixels, while the cursor is locked or the right button is held; 0 otherwise.</summary>
        public static float OrbitMouseDelta
        {
            get
            {
                Mouse m = Mouse.current;
                if (Suppressed || m == null) return 0f;
                if (Cursor.lockState != CursorLockMode.Locked && !m.rightButton.isPressed) return 0f;
                return m.delta.ReadValue().x;
            }
        }

        /// <summary>Esc: let go of the cursor.</summary>
        public static bool ReleaseCursorPressed => Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;

        /// <summary>A left click, which takes the cursor while it is free.</summary>
        public static bool ClickPressed => !Suppressed && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;

        public static bool DashPressed => !Suppressed && (
            (Keyboard.current != null && Keyboard.current.leftShiftKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame));

        public static bool StrikePressed => !Suppressed && (
            (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) ||
            (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame));

    }
}
