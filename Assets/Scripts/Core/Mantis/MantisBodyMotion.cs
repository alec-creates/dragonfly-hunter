using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Turns <see cref="MantisLocomotion"/>'s caps and an <see cref="MantisIntent"/> into the velocity the mantis body
    /// should have, and says where a held victim hangs. Plain math so the host's physics glue stays thin and the rules
    /// can be tested without a scene. The mantis is rooted while it strikes or holds: it can still turn, never walk.
    /// </summary>
    public static class MantisBodyMotion
    {
        /// <summary>Downward speed, in m/s, that keeps a walking mantis on slopes instead of skating off them.</summary>
        public const float GroundStick = 2f;
        /// <summary>
        /// Seconds a standing mantis is still pressed down, to settle after a landing or a walk. After that it holds its spot:
        /// its body is frictionless, so pressing on would slide it down any slope.
        /// </summary>
        public const float SettleSeconds = 0.2f;
        /// <summary>
        /// Downward speed, in m/s, while settling. Closes the ground probe's reach within <see cref="SettleSeconds"/>, and
        /// slides the body at most half this fast over the ground on any slope.
        /// </summary>
        public const float SettleSpeed = 1f;
        /// <summary>
        /// Moving this much faster over the ground than it asked to, in m/s, means something shoved the mantis. Above what
        /// <see cref="GroundStick"/> alone adds going down a slope.
        /// </summary>
        public const float ShoveMargin = 1.5f;
        /// <summary>The same for a mantis that asked to stand still, where only <see cref="SettleSpeed"/> can move it.</summary>
        public const float RestShoveMargin = 0.7f;
        /// <summary>How far ahead of the mantis's centre, in metres, a held bug hangs (before the forelegs' reach).</summary>
        public const float HoldDistance = 0.9f;
        /// <summary>How high above the mantis's centre a held bug hangs.</summary>
        public const float HoldHeight = 0.45f;
        /// <summary>A stick pushed less than this through a pounce counts as idle: the pounce goes straight ahead.</summary>
        public const float PounceStickDeadZone = 0.2f;

        /// <summary>
        /// The world velocity for this tick. Horizontal speed follows the stick in the intent's facing, capped by the
        /// locomotion state (walk, sprint, stalk, pounce or glide speed). A pounce always bursts at full speed: along the
        /// stick however gently it is pushed, or straight ahead along the facing with the stick idle. Vertical speed is the locomotion's while airborne, or a small ground
        /// stick while walking (gentler while settling in place, then none).
        /// <paramref name="rooted"/> (a wind-up or a hold) stops walking but not falling.
        /// </summary>
        public static Vector3 Velocity(MantisLocomotion locomotion, in MantisIntent intent, bool rooted)
        {
            float vertical = locomotion.IsAirborne ? locomotion.VerticalVelocity
                : locomotion.State == MantisMoveState.Walking ? -GroundStick
                : locomotion.RestSeconds > SettleSeconds ? 0f : -SettleSpeed;
            // Grounded but not walking covers a stick pushed too lightly to count.
            if (locomotion.State == MantisMoveState.Grounded || (rooted && !locomotion.IsAirborne)) return new Vector3(0f, vertical, 0f);

            float radians = intent.Yaw * Mathf.Deg2Rad;
            float sin = Mathf.Sin(radians);
            float cos = Mathf.Cos(radians);
            float speed = locomotion.HorizontalSpeedCap;
            Vector2 move = intent.Move;
            if (locomotion.IsPouncing)
                move = move.sqrMagnitude < PounceStickDeadZone * PounceStickDeadZone ? Vector2.up : move.normalized;
            // Unity's yaw: forward is +z at 0 degrees and +x at 90; right is forward turned a quarter clockwise.
            float x = (move.y * sin + move.x * cos) * speed;
            float z = (move.y * cos - move.x * sin) * speed;
            return new Vector3(x, vertical, z);
        }

        /// <summary>
        /// The speed camouflage judges, in m/s. On the ground it is the speed the host told the body to walk at
        /// (<paramref name="commanded"/>), so a slope or a wall that slows the body never reads as holding still, and one that
        /// hurries it never spoils a stalk. In the air, or when something shoves the body well past its own pace, it is the
        /// <paramref name="actual"/> velocity.
        /// </summary>
        public static float CoverSpeed(bool airborne, float commanded, Vector3 actual)
        {
            if (airborne) return actual.magnitude;
            float ground = Mathf.Sqrt(actual.x * actual.x + actual.z * actual.z);
            return ground > commanded + (commanded > 0f ? ShoveMargin : RestShoveMargin) ? ground : commanded;
        }

        /// <summary>Turns <paramref name="current"/> toward <paramref name="target"/> by at most <paramref name="maxStep"/> degrees.</summary>
        public static float TurnToward(float current, float target, float maxStep)
        {
            if (float.IsNaN(target) || float.IsInfinity(target)) return current;
            float delta = Mathf.DeltaAngle(current, target);
            if (!(maxStep > 0f)) return current;
            if (delta > maxStep) delta = maxStep;
            else if (delta < -maxStep) delta = -maxStep;
            float next = (current + delta) % 360f;
            return next < 0f ? next + 360f : next;
        }

        /// <summary>Where a held bug is pinned: in front of the forelegs, scaled by their reach.</summary>
        public static Vector3 HoldPoint(Vector3 mantisPosition, float yawDegrees, float reachScale)
        {
            float reach = reachScale > 0f && !float.IsInfinity(reachScale) ? reachScale : 1f;
            float radians = yawDegrees * Mathf.Deg2Rad;
            float distance = HoldDistance * reach;
            return new Vector3(
                mantisPosition.x + Mathf.Sin(radians) * distance,
                mantisPosition.y + HoldHeight,
                mantisPosition.z + Mathf.Cos(radians) * distance);
        }
    }
}
