using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The juvenile camera's orbit and the camera-relative controls that go with it: the player swings the top-down
    /// camera round the juvenile (mouse, or the gamepad right stick), and W always walks the way the camera looks, A / D strafe across it.
    /// Yaw is in degrees, Unity's convention: 0 looks along +Z, 90 along +X. Plain maths, so it is tested without a scene.
    /// </summary>
    public static class JuvenileOrbit
    {
        /// <summary>Degrees of orbit per pixel of horizontal mouse movement.</summary>
        public const float DefaultMouseDegreesPerPixel = 0.12f;

        /// <summary>Degrees per second the gamepad right stick swings the camera at full tilt.</summary>
        public const float DefaultKeyDegreesPerSecond = 120f;

        /// <summary>How fast the camera's yaw catches up with the player's (higher is snappier).</summary>
        public const float DefaultSharpness = 14f;

        /// <summary>
        /// The player's wanted yaw after this frame's input: <paramref name="mouseDeltaX"/> pixels of mouse (already
        /// filtered to "cursor locked or right button held" by the caller) and a -1..1 <paramref name="keyAxis"/>
        /// (the right stick: -1 left, +1 right). Non-finite input is ignored. Wrapped to 0..360.
        /// </summary>
        public static float Step(float yaw, float mouseDeltaX, float keyAxis, float degreesPerPixel, float keyDegreesPerSecond, float deltaTime)
        {
            float mouse = Finite(mouseDeltaX) * Finite(degreesPerPixel);
            float keys = Mathf.Clamp(Finite(keyAxis), -1f, 1f) * Finite(keyDegreesPerSecond) * Mathf.Max(0f, Finite(deltaTime));
            return Wrap(Finite(yaw) + mouse + keys);
        }

        /// <summary>
        /// Eases <paramref name="current"/> toward <paramref name="target"/> the short way round, frame-rate independent.
        /// A zero or negative <paramref name="sharpness"/> snaps.
        /// </summary>
        public static float Smooth(float current, float target, float sharpness, float deltaTime)
        {
            if (!(sharpness > 0f)) return Wrap(target);
            float t = 1f - Mathf.Exp(-sharpness * Mathf.Max(0f, Finite(deltaTime)));
            return Wrap(current + Mathf.DeltaAngle(current, target) * t);
        }

        /// <summary>A camera offset authored for yaw 0 (behind = -Z), swung round to <paramref name="yaw"/>.</summary>
        public static Vector3 Offset(Vector3 offset, float yaw) => Quaternion.Euler(0f, yaw, 0f) * offset;

        /// <summary>
        /// The world direction (y = 0, length at most 1) a move stick of <paramref name="input"/> (x = strafe, y = forward)
        /// means under a camera looking along <paramref name="yaw"/>: W along the camera's horizontal facing, D to its right.
        /// </summary>
        public static Vector3 MoveDirection(Vector2 input, float yaw)
        {
            float x = Finite(input.x);
            float y = Finite(input.y);
            float length = Mathf.Sqrt(x * x + y * y);
            if (length > 1f)
            {
                x /= length;
                y /= length;
            }
            float radians = Finite(yaw) * Mathf.Deg2Rad;
            float sin = Mathf.Sin(radians);
            float cos = Mathf.Cos(radians);
            // Forward is (sin, 0, cos); right is forward turned a quarter clockwise: (cos, 0, -sin).
            return new Vector3(x * cos + y * sin, 0f, y * cos - x * sin);
        }

        /// <summary>The horizontal facing, in degrees, of a <paramref name="forward"/> vector (yaw 0 for a flat or zero one).</summary>
        public static float YawOf(Vector3 forward)
        {
            if (forward.x * forward.x + forward.z * forward.z < 1e-8f) return 0f;
            return Wrap(Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg);
        }

        /// <summary>Degrees wrapped to 0..360.</summary>
        public static float Wrap(float degrees)
        {
            float d = Finite(degrees) % 360f;
            return d < 0f ? d + 360f : d;
        }

        private static float Finite(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 0f : value;
    }
}
