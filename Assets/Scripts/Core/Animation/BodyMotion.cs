using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// How a body is moving, smoothed for animation and measured only from where it was and is. That reads the same for the
    /// local player, another player's puppet and an NPC, so nothing has to be sent for a bug to look alive everywhere.
    /// </summary>
    public sealed class BodyMotion
    {
        // Faster than any dash: a respawn or a body swap, not travel.
        private const float TeleportSpeed = 70f;
        private const float SmoothSeconds = 0.1f;

        private Vector3 lastPosition;
        private float lastYaw;
        private bool started;

        public Vector3 Velocity { get; private set; }
        /// <summary>The velocity in the body's own axes, yaw only: x to its right, y up, z ahead.</summary>
        public Vector3 LocalVelocity { get; private set; }
        /// <summary>Degrees per second, positive to the right.</summary>
        public float TurnRate { get; private set; }
        public float Speed { get; private set; }
        public float GroundSpeed { get; private set; }
        public float Climb => Velocity.y;

        /// <summary>Forgets the past, so the next sample starts from rest.</summary>
        public void Restart()
        {
            started = false;
            Velocity = LocalVelocity = Vector3.zero;
            TurnRate = Speed = GroundSpeed = 0f;
        }

        public void Sample(Vector3 position, float yaw, float deltaTime)
        {
            if (!(deltaTime > 0f)) return;
            Vector3 measured = (position - lastPosition) / deltaTime;
            float turn = Mathf.DeltaAngle(lastYaw, yaw) / deltaTime;
            lastPosition = position;
            lastYaw = yaw;
            if (!started || measured.sqrMagnitude > TeleportSpeed * TeleportSpeed)
            {
                started = true;
                return;
            }
            float ease = 1f - Mathf.Exp(-deltaTime / SmoothSeconds);
            Velocity = Vector3.Lerp(Velocity, measured, ease);
            TurnRate = Mathf.Lerp(TurnRate, turn, ease);
            LocalVelocity = Quaternion.Euler(0f, -yaw, 0f) * Velocity;
            Speed = Velocity.magnitude;
            GroundSpeed = new Vector2(Velocity.x, Velocity.z).magnitude;
        }
    }
}
