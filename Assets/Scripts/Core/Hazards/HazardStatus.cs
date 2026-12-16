namespace DragonflyHunter.Core
{
    /// <summary>
    /// What hazard plants are doing to one bug's movement: held fast for a moment, then slowed. The slow only starts
    /// counting down once the hold lets go. A bug that was just held cannot be held again until its regrab time passes,
    /// so it can always pull free. Plain C#; the deciding machine keeps one per bug, and a player's own machine mirrors it
    /// to move its body.
    /// </summary>
    public sealed class HazardStatus
    {
        private float holdLeft;
        private float slowLeft;
        private float slowScale = 1f;
        private float regrabLeft;

        public bool IsHeld => holdLeft > 0f;
        public bool IsSlowed => slowLeft > 0f && slowScale < 1f;
        public bool IsActive => IsHeld || IsSlowed;
        public float HoldRemaining => holdLeft;
        public float SlowRemaining => slowLeft;
        public bool CanBeHeld => regrabLeft <= 0f;

        /// <summary>Speed multiplier now: 0 while held, the slow while slowed, otherwise 1.</summary>
        public float SpeedScale => IsHeld ? 0f : IsSlowed ? slowScale : 1f;

        /// <summary>
        /// Applies a touch's hold and slow. Returns true when something new started (a hold, or a slow that had run low),
        /// which is when the deciding machine tells the bug's owner; refreshing a slow that is still well under way does not.
        /// </summary>
        public bool Apply(in HazardContact contact)
        {
            bool changed = false;
            if (contact.Holds && !IsHeld && CanBeHeld)
            {
                holdLeft = contact.HoldSeconds;
                regrabLeft = contact.HoldSeconds + contact.RegrabSeconds;
                changed = true;
            }
            if (contact.Slows)
            {
                if (!IsSlowed || slowLeft < contact.SlowSeconds * 0.5f || contact.SlowScale < slowScale) changed = true;
                if (!IsSlowed || contact.SlowScale < slowScale) slowScale = contact.SlowScale;
                if (contact.SlowSeconds > slowLeft) slowLeft = contact.SlowSeconds;
            }
            return changed;
        }

        /// <summary>Copies a status the deciding machine sent (a player's own machine mirrors the host's).</summary>
        public void Mirror(float holdSeconds, float slowSeconds, float scale)
        {
            if (holdSeconds > holdLeft) holdLeft = holdSeconds;
            if (slowSeconds > 0f && scale < 1f)
            {
                if (!IsSlowed || scale < slowScale) slowScale = scale < 0.1f ? 0.1f : scale;
                if (slowSeconds > slowLeft) slowLeft = slowSeconds;
            }
        }

        public void Tick(float deltaTime)
        {
            if (!(deltaTime > 0f)) return;
            if (regrabLeft > 0f) regrabLeft -= deltaTime;
            if (holdLeft > 0f)
            {
                holdLeft -= deltaTime;
                if (holdLeft < 0f) holdLeft = 0f;
                return;
            }
            if (slowLeft > 0f)
            {
                slowLeft -= deltaTime;
                if (slowLeft <= 0f)
                {
                    slowLeft = 0f;
                    slowScale = 1f;
                }
            }
        }

        public void Clear()
        {
            holdLeft = 0f;
            slowLeft = 0f;
            slowScale = 1f;
            regrabLeft = 0f;
        }
    }
}
