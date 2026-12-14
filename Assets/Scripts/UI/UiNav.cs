using UnityEngine;
using UnityEngine.InputSystem;

namespace DragonflyHunter.UI
{
    /// <summary>
    /// Keyboard and gamepad focus for one IMGUI menu. Each OnGUI pass registers its controls in order with
    /// <see cref="Item"/>; up/down (arrows, W/S, d-pad, left stick) moves the focus, Enter/Space/gamepad A presses it,
    /// left/right adjusts sliders and switches, and Esc/gamepad B is <see cref="BackPressed"/>. Moving the mouse over
    /// a control focuses it, so mouse and keys never disagree about what is highlighted.
    /// Call <see cref="Poll"/> from Update and <see cref="BeginPass"/>/<see cref="EndPass"/> around the controls.
    /// </summary>
    public sealed class UiNav
    {
        private const float RepeatDelay = 0.38f;
        private const float RepeatRate = 0.11f;
        private const float StickThreshold = 0.6f;

        private int focus;
        private int count;
        private int registering;
        private bool submit;
        private int horizontal;
        private bool mouseMoved;
        private int heldDirection;
        private float nextRepeat;
        private bool hasFocus;

        public int Focus => focus;

        /// <summary>True on the frame Esc or gamepad B was pressed. Cleared by the next Poll.</summary>
        public bool BackPressed { get; private set; }

        /// <summary>Focus the first control and forget pending presses (use when a screen opens).</summary>
        public void Reset(int first = 0)
        {
            focus = first;
            submit = false;
            horizontal = 0;
            BackPressed = false;
            hasFocus = true;
        }

        /// <summary>Reads keys, pad and mouse once per frame.</summary>
        public void Poll()
        {
            Keyboard k = Keyboard.current;
            Gamepad g = Gamepad.current;
            Mouse m = Mouse.current;

            BackPressed = (k != null && k.escapeKey.wasPressedThisFrame) || (g != null && g.buttonEast.wasPressedThisFrame);
            if ((k != null && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame)) ||
                (g != null && g.buttonSouth.wasPressedThisFrame))
                submit = true;
            if (m != null && m.delta.ReadValue().sqrMagnitude > 0.5f) mouseMoved = true;

            int vertical = 0;
            int side = 0;
            if (k != null)
            {
                if (k.upArrowKey.isPressed || k.wKey.isPressed) vertical -= 1;
                if (k.downArrowKey.isPressed || k.sKey.isPressed) vertical += 1;
                if (k.leftArrowKey.isPressed || k.aKey.isPressed) side -= 1;
                if (k.rightArrowKey.isPressed || k.dKey.isPressed) side += 1;
            }
            if (g != null)
            {
                Vector2 stick = g.leftStick.ReadValue();
                if (g.dpad.up.isPressed || stick.y > StickThreshold) vertical -= 1;
                if (g.dpad.down.isPressed || stick.y < -StickThreshold) vertical += 1;
                if (g.dpad.left.isPressed || stick.x < -StickThreshold) side -= 1;
                if (g.dpad.right.isPressed || stick.x > StickThreshold) side += 1;
            }
            vertical = Mathf.Clamp(vertical, -1, 1);
            side = Mathf.Clamp(side, -1, 1);

            // One code per held direction, so holding repeats at a steady rate.
            int direction = vertical != 0 ? vertical * 2 : side;
            if (direction == 0)
            {
                heldDirection = 0;
                return;
            }
            float now = Time.unscaledTime;
            if (direction == heldDirection && now < nextRepeat) return;
            nextRepeat = now + (direction == heldDirection ? RepeatRate : RepeatDelay);
            heldDirection = direction;

            if (vertical != 0) Move(vertical);
            else horizontal = side;
        }

        private void Move(int step)
        {
            if (count <= 0) return;
            if (!hasFocus)
            {
                hasFocus = true;
                return;
            }
            focus = ((focus + step) % count + count) % count;
        }

        /// <summary>Start registering controls for this OnGUI pass.</summary>
        public void BeginPass() => registering = 0;

        /// <summary>Finish the pass. Presses are consumed only on Repaint, which happens once per frame.</summary>
        public void EndPass()
        {
            count = registering;
            if (focus >= count) focus = Mathf.Max(0, count - 1);
            if (Event.current.type != EventType.Repaint) return;
            submit = false;
            horizontal = 0;
            mouseMoved = false;
        }

        /// <summary>The index the next registered control will get.</summary>
        public int NextId => registering;

        /// <summary>Registers a control and returns its index. Hovering it with a moving mouse focuses it.</summary>
        public int Item(Rect rect)
        {
            int id = registering++;
            if (mouseMoved && rect.Contains(Event.current.mousePosition))
            {
                focus = id;
                hasFocus = true;
            }
            return id;
        }

        public bool IsFocused(int id) => hasFocus && id == focus;

        public void SetFocus(int id)
        {
            focus = id;
            hasFocus = true;
        }

        /// <summary>True once when the focused control is pressed with Enter, Space or gamepad A.</summary>
        public bool Submitted(int id) => submit && IsFocused(id) && Event.current.type == EventType.Repaint;

        /// <summary>-1 or +1 once when left/right is pressed (or repeats) on the focused control; otherwise 0.</summary>
        public int Horizontal(int id) => IsFocused(id) && Event.current.type == EventType.Repaint ? horizontal : 0;
    }
}
