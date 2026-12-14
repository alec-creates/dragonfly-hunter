using UnityEngine;
using UnityEngine.InputSystem;

namespace DragonflyHunter.Nymph
{
    /// <summary>
    /// Reads nymph controls straight from keyboard, mouse and gamepad (Input System package).
    /// Kept in one place so it is easy to swap for an Input Actions asset later.
    ///
    /// Keyboard/mouse: W/S (or up/down) to swim forward and back, A/D (or left/right) to turn, Shift to dash, Space or left click to strike.
    /// Gamepad: left stick up/down to swim, left/right to turn, B/Circle to dash, A/Cross to strike.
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

        public static bool DashPressed => !Suppressed && (
            (Keyboard.current != null && Keyboard.current.leftShiftKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame));

        public static bool StrikePressed => !Suppressed && (
            (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) ||
            (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame));

    }
}
