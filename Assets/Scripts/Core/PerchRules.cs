namespace DragonflyHunter.Core
{
    /// <summary>
    /// When a hovering dragonfly counts as perched: it has to hang low and slow over a surface, asking for nothing, for a
    /// moment. Once down it stays until the player wants to fly, so wind or a wobble never knocks it off.
    /// </summary>
    public sealed class PerchRules
    {
        public const float DefaultSettleSeconds = 0.45f;
        public const float DefaultMaxHeight = 1.2f;
        public const float DefaultMaxSpeed = 1.2f;

        // Fixed steps summed as floats can stop a hair short of the settle time.
        private const float Tolerance = 1e-5f;

        private readonly float settleSeconds;
        private float settled;

        public PerchRules(float settleSeconds = DefaultSettleSeconds, float maxHeight = DefaultMaxHeight,
                          float maxSpeed = DefaultMaxSpeed)
        {
            this.settleSeconds = settleSeconds;
            MaxHeight = maxHeight;
            MaxSpeed = maxSpeed;
        }

        public float MaxHeight { get; }
        public float MaxSpeed { get; }
        public bool IsPerched { get; private set; }

        public bool Tick(float deltaTime, bool hasSurface, float heightAbove, float speed, bool wantsToFly)
        {
            if (!(deltaTime > 0f) || float.IsInfinity(deltaTime)) return IsPerched;
            if (IsPerched)
            {
                if (wantsToFly || !hasSurface) TakeOff();
                return IsPerched;
            }

            bool settling = hasSurface && heightAbove >= 0f && heightAbove <= MaxHeight && speed <= MaxSpeed && !wantsToFly;
            settled = settling ? settled + deltaTime : 0f;
            IsPerched = settling && settled + Tolerance >= settleSeconds;
            return IsPerched;
        }

        public void TakeOff()
        {
            IsPerched = false;
            settled = 0f;
        }
    }
}
