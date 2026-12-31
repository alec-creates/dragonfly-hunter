using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// How far along its line an intercept dash has flown. It leaps off faster than its average speed, holds just under it,
    /// and brakes hard once past the meeting point. The curve is shaped so the point is still reached exactly when
    /// <see cref="InterceptSolver"/> said it would be, which assumes one steady speed. Only distance is kept: the line was
    /// fixed at release and nothing here can bend it.
    /// </summary>
    public struct InterceptDash
    {
        public const float LaunchSpeed = 1.35f;
        public const float LaunchShare = 0.25f;
        // Whatever the launch gains, the rest of the flight gives back: the average over the way to the point stays 1.
        public const float HoldSpeed = (1f - LaunchShare * LaunchSpeed * 0.5f) / (1f - LaunchShare * 0.5f);
        public const float EndSpeed = 0.35f;

        private readonly float speed;
        private readonly float meetSeconds;
        private readonly float settleSeconds;
        // Kept, not re-added on each check: Mono compares a fresh sum at higher precision, and the dash would never end.
        private readonly float totalSeconds;
        private float elapsed;

        /// <param name="meetDistance">Metres to the predicted meeting point.</param>
        /// <param name="speed">The steady speed the prediction was made for.</param>
        /// <param name="settleDistance">Metres flown past the point while braking, so the legs sweep through it.</param>
        public InterceptDash(float meetDistance, float speed, float settleDistance)
        {
            this.speed = Mathf.Max(0.01f, speed);
            meetSeconds = Mathf.Max(0f, meetDistance) / this.speed;
            settleSeconds = 2f * Mathf.Max(0f, settleDistance) / (this.speed * (HoldSpeed + EndSpeed));
            totalSeconds = meetSeconds + settleSeconds;
            elapsed = 0f;
        }

        public float Speed => speed;
        public bool IsActive => elapsed < totalSeconds;

        /// <summary>
        /// Metres to fly in the next <paramref name="deltaTime"/> seconds. The step that finishes the dash carries on at
        /// the end speed, so what is handed back to normal flight does not depend on how the steps fell.
        /// </summary>
        public float Step(float deltaTime)
        {
            if (!IsActive || !(deltaTime > 0f)) return 0f;
            float from = DistanceAt(elapsed);
            float left = totalSeconds - elapsed;
            if (deltaTime < left)
            {
                elapsed += deltaTime;
                return DistanceAt(elapsed) - from;
            }
            elapsed = totalSeconds;
            return DistanceAt(elapsed) - from + (deltaTime - left) * EndSpeed * speed;
        }

        private float DistanceAt(float time)
        {
            float launchSeconds = meetSeconds * LaunchShare;
            if (time < launchSeconds) return speed * Eased(time, launchSeconds, LaunchSpeed, HoldSpeed);
            float flown = Eased(launchSeconds, launchSeconds, LaunchSpeed, HoldSpeed);
            if (time < meetSeconds) return speed * (flown + (time - launchSeconds) * HoldSpeed);
            flown += (meetSeconds - launchSeconds) * HoldSpeed;
            return speed * (flown + Eased(time - meetSeconds, settleSeconds, HoldSpeed, EndSpeed));
        }

        /// <summary>The area under a speed that slides evenly between two values over <paramref name="length"/> seconds.</summary>
        private static float Eased(float time, float length, float from, float to) =>
            length > 0f ? from * time - (from - to) * time * time / (2f * length) : 0f;
    }
}
