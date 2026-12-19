using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>Who gets one frame's mouse-wheel scroll in the creature editor. Exactly one, or nobody.</summary>
    public enum CreatureScrollTarget
    {
        /// <summary>No scroll this frame.</summary>
        None,
        /// <summary>The pointer is over a UI panel: the panel scrolls and nothing in the 3D view reacts.</summary>
        Ui,
        /// <summary>The pointer is on a spine peg: that peg grows or shrinks and the camera does not zoom.</summary>
        Peg,
        /// <summary>The pointer is over empty space or the body: the orbit camera zooms.</summary>
        Camera,
    }

    /// <summary>
    /// The creature editor's single per-frame scroll decision, so a wheel notch can never both resize a peg and zoom
    /// the camera (or reach the 3D view through a panel). Priority: UI panel, then peg, then camera.
    /// </summary>
    public static class CreatureScrollRouter
    {
        /// <summary>Scroll smaller than this (in wheel units) is treated as no scroll.</summary>
        public const float DeadZone = 0.01f;

        /// <summary>
        /// Routes <paramref name="scrollDelta"/> to exactly one target. <paramref name="pegsEditable"/> is false when
        /// pegs are hidden (pegs off, or the Animate tab), in which case a peg under the pointer does not count.
        /// </summary>
        public static CreatureScrollTarget Route(float scrollDelta, bool pointerOverUi, bool pointerOverPeg, bool pegsEditable = true)
        {
            if (float.IsNaN(scrollDelta) || Mathf.Abs(scrollDelta) <= DeadZone) return CreatureScrollTarget.None;
            if (pointerOverUi) return CreatureScrollTarget.Ui;
            if (pointerOverPeg && pegsEditable) return CreatureScrollTarget.Peg;
            return CreatureScrollTarget.Camera;
        }

        /// <summary>
        /// As <see cref="Route(float, bool, bool, bool)"/>, with the sticky peg-wheel lock: while
        /// <paramref name="pegWheelLocked"/> (a peg was scrolled a moment ago and the cursor has not wandered off), the
        /// wheel stays on that peg even if the cursor is no longer over its handle. A peg target always keeps the scroll,
        /// including when the peg is already at its smallest or largest size: the peg just stops changing and the camera
        /// never zooms.
        /// </summary>
        public static CreatureScrollTarget Route(float scrollDelta, bool pointerOverUi, bool pointerOverPeg, bool pegsEditable, bool pegWheelLocked)
        {
            return Route(scrollDelta, pointerOverUi, pointerOverPeg || pegWheelLocked, pegsEditable);
        }

        /// <summary>
        /// True when a peg scrolled a moment ago should keep the wheel even though the cursor slipped off its (now
        /// smaller) handle: within <paramref name="holdSeconds"/> of the last peg scroll and within
        /// <paramref name="holdPixels"/> of the peg on screen.
        /// </summary>
        public static bool KeepsPeg(float secondsSinceLastPegScroll, float pixelsFromPeg, float holdSeconds, float holdPixels)
        {
            return secondsSinceLastPegScroll >= 0f && secondsSinceLastPegScroll <= holdSeconds && pixelsFromPeg <= holdPixels;
        }
    }
}
