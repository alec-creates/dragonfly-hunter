using UnityEngine;
using UnityEngine.InputSystem;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Reads adult dragonfly controls from keyboard, mouse and gamepad (Input System package).
    ///
    /// Keyboard/mouse: mouse to look, WASD to fly forward/back and strafe, Space to climb, Ctrl or C to drop,
    /// Shift to dash, right click to flutter (moth), Q for Dust Burst (moth), Esc to free the cursor.
    /// Gamepad: right stick to look, left stick to fly, RB climb, LB drop, A/Cross or RT to dash, B/Circle to flutter,
    /// LT for Dust Burst.
    /// The dragonfly holds right click (or B/Circle) to focus on prey and lets go to intercept it.
    /// The mantis walks with the same move and look, sprints with Shift (left stick press), stalks with the drop control
    /// (Ctrl, C or LB held), pounces with Space (A/Cross;
    /// hold it in the air to glide with gliding wings) and grabs with right click or Q (LT). A grabbed bug mashes Space (RB) to break free, or dashes out.
    /// Interact (lay eggs) and restart live in <see cref="DragonflyHunter.Core.CommonInput"/>.
    /// </summary>
    public static class FlightInput
    {
        /// <summary>True while a menu (the pause menu) is open: every flight control reads as idle.</summary>
        public static bool Suppressed { get; set; }

        /// <summary>The player's gamepad look sensitivity setting (1 = as tuned). Set by the settings applier.</summary>
        public static float StickSensitivity { get; set; } = 1f;

        // Domain reload is off in this project, so statics outlive a play session.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Suppressed = false;
            MouseSensitivity = 1f;
            StickSensitivity = 1f;
        }

        /// <summary>x = strafe, y = forward. Clamped to length 1.</summary>
        public static Vector2 Move
        {
            get
            {
                Vector2 move = Vector2.zero;
                if (Suppressed) return move;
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
                if (Suppressed) return v;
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

        /// <summary>The player's mouse sensitivity setting (1 = as tuned). Set by the settings applier.</summary>
        public static float MouseSensitivity { get; set; } = 1f;

        /// <summary>Mouse movement this frame, in pixels, times <see cref="MouseSensitivity"/>. Only read while the cursor is locked.</summary>
        public static Vector2 MouseLookDelta =>
            !Suppressed && Mouse.current != null && Cursor.lockState == CursorLockMode.Locked
                ? Mouse.current.delta.ReadValue() * MouseSensitivity
                : Vector2.zero;

        /// <summary>Right stick, -1 to 1 on each axis, times <see cref="StickSensitivity"/>.</summary>
        public static Vector2 StickLook => !Suppressed && Gamepad.current != null ? Gamepad.current.rightStick.ReadValue() * StickSensitivity : Vector2.zero;

        public static bool DartPressed => !Suppressed && (
            (Keyboard.current != null && Keyboard.current.leftShiftKey.wasPressedThisFrame) ||
            (Gamepad.current != null && (Gamepad.current.buttonSouth.wasPressedThisFrame || Gamepad.current.rightTrigger.wasPressedThisFrame)));

        /// <summary>The moth's evasive flutter: right click while flying (cursor locked), or B/Circle.</summary>
        public static bool FlutterPressed => !Suppressed && (
            (Mouse.current != null && Cursor.lockState == CursorLockMode.Locked && Mouse.current.rightButton.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame));

        /// <summary>The dragonfly's focus, held: right button while flying (cursor locked), or B/Circle.</summary>
        public static bool FocusHeld => !Suppressed && (
            (Mouse.current != null && Cursor.lockState == CursorLockMode.Locked && Mouse.current.rightButton.isPressed) ||
            (Gamepad.current != null && Gamepad.current.buttonEast.isPressed));

        /// <summary>The focus button was let go this frame: the dragonfly strikes.</summary>
        public static bool FocusReleased => !Suppressed && (
            (Mouse.current != null && Cursor.lockState == CursorLockMode.Locked && Mouse.current.rightButton.wasReleasedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.buttonEast.wasReleasedThisFrame));

        /// <summary>The species' signature ability (the moth's Dust Burst): Q, or the left trigger.</summary>
        public static bool AbilityPressed => !Suppressed && (
            (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.leftTrigger.wasPressedThisFrame));

        /// <summary>Bite another bug: left click while flying (cursor locked), F, or the gamepad's west button.</summary>
        public static bool BitePressed => !Suppressed && (
            (Mouse.current != null && Cursor.lockState == CursorLockMode.Locked && Mouse.current.leftButton.wasPressedThisFrame) ||
            (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame));

        /// <summary>Fleeing: the dart / flutter button held down. Drains flee stamina while held.</summary>
        public static bool FleeHeld => !Suppressed && (
            (Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed) ||
            (Gamepad.current != null && (Gamepad.current.buttonSouth.isPressed || Gamepad.current.rightTrigger.isPressed)));

        /// <summary>Mantis pounce: Space, or A/Cross. Only the press counts.</summary>
        public static bool HopPressed => !Suppressed && (
            (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.buttonSouth.wasPressedThisFrame));

        /// <summary>Mantis sprint: Shift held, or the gamepad's left stick pressed in.</summary>
        public static bool SprintHeld => !Suppressed && (
            (Keyboard.current != null && Keyboard.current.leftShiftKey.isPressed) ||
            (Gamepad.current != null && Gamepad.current.leftStickButton.isPressed));

        /// <summary>Mantis stalk: Ctrl or C held, or LB. Apart from <see cref="Vertical"/>, where a pounce's Space would cancel it.</summary>
        public static bool StalkHeld => !Suppressed && (
            (Keyboard.current != null && (Keyboard.current.leftCtrlKey.isPressed || Keyboard.current.cKey.isPressed)) ||
            (Gamepad.current != null && Gamepad.current.leftShoulder.isPressed));

        /// <summary>Mantis glide: the hop button held while airborne (only with gliding wings).</summary>
        public static bool GlideHeld => !Suppressed && (
            (Keyboard.current != null && Keyboard.current.spaceKey.isPressed) ||
            (Gamepad.current != null && Gamepad.current.buttonSouth.isPressed));

        /// <summary>Mantis grab: right click while walking (cursor locked), Q, or the left trigger.</summary>
        public static bool GrabPressed => !Suppressed && (
            (Mouse.current != null && Cursor.lockState == CursorLockMode.Locked && Mouse.current.rightButton.wasPressedThisFrame) ||
            (Keyboard.current != null && Keyboard.current.qKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.leftTrigger.wasPressedThisFrame));

        /// <summary>A grabbed bug struggling: each press of Space or RB counts toward breaking free.</summary>
        public static bool EscapeMashPressed => !Suppressed && (
            (Keyboard.current != null && Keyboard.current.spaceKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.rightShoulder.wasPressedThisFrame));

        public static bool ReleaseCursorPressed => Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame;

        public static bool ClickPressed => !Suppressed && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
    }
}
