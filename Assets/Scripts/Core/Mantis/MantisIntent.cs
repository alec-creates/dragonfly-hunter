using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// What a mantis player wants this tick: the stick, the facing the camera chose, and the pounce/glide/sprint/stalk buttons. The owner
    /// reads it from input and sends it; the host (or an offline game) feeds it to <see cref="MantisLocomotion"/>.
    /// <see cref="Sanitized"/> is the host's guard against a bad or hostile client: it never trusts the raw values.
    /// </summary>
    public readonly struct MantisIntent
    {
        /// <summary>x = strafe, y = forward, length at most 1.</summary>
        public readonly Vector2 Move;
        /// <summary>Facing in degrees, 0 to 360.</summary>
        public readonly float Yaw;
        public readonly bool HopPressed;
        public readonly bool GlideHeld;
        /// <summary>True while the sprint input is down.</summary>
        public readonly bool SprintHeld;
        /// <summary>True while the stalk input is down: creep instead of walking.</summary>
        public readonly bool StalkHeld;

        public MantisIntent(Vector2 move, float yaw, bool hopPressed, bool glideHeld, bool sprintHeld = false, bool stalkHeld = false)
        {
            Move = move;
            Yaw = yaw;
            HopPressed = hopPressed;
            GlideHeld = glideHeld;
            SprintHeld = sprintHeld;
            StalkHeld = stalkHeld;
        }

        /// <summary>The magnitude <see cref="MantisLocomotion.Tick"/> takes.</summary>
        public float MoveMagnitude => Move.magnitude;

        /// <summary>A copy with NaN or infinite values zeroed, the stick clamped to length 1 and the yaw wrapped.</summary>
        public MantisIntent Sanitized()
        {
            float x = Finite(Move.x);
            float y = Finite(Move.y);
            float length = Mathf.Sqrt(x * x + y * y);
            if (length > 1f)
            {
                x /= length;
                y /= length;
            }
            float yaw = Finite(Yaw) % 360f;
            if (yaw < 0f) yaw += 360f;
            return new MantisIntent(new Vector2(x, y), yaw, HopPressed, GlideHeld, SprintHeld, StalkHeld);
        }

        /// <summary>This intent with the one-shot hop spent, so a held frame never hops twice.</summary>
        public MantisIntent WithoutHop() => new MantisIntent(Move, Yaw, false, GlideHeld, SprintHeld, StalkHeld);

        private static float Finite(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 0f : value;
    }
}
