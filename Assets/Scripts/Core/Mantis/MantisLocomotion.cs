namespace DragonflyHunter.Core
{
    /// <summary>
    /// Mantis movement rules: a slow walk, a cooldown-gated hop, and a glide that exists only with a part granting
    /// <see cref="PartAbility.Glide"/>. There is no flight and no sustained climb: upward speed comes from a hop
    /// alone, is cut at <see cref="MantisMoveTuning.HopAirTimeCap"/>, and a glide always sinks. The caller (host or owner)
    /// feeds input and the grounded flag from its physics and applies the outputs. Deterministic: no clock, no scene reads.
    /// Glide speed is scaled by the build's <see cref="Stat.FlySpeed"/> multiplier (which already holds the wing parts and
    /// the 20% floor); only the ability flag matters for whether a glide happens, so a foreign 0.75x strength is irrelevant.
    /// </summary>
    public sealed class MantisLocomotion
    {
        private readonly MantisMoveTuning tuning;
        private float glideSpeed;
        private float turnRate;
        private float hopCooldown;
        private bool hopped;

        public MantisLocomotion(MantisMoveTuning tuning, PartBuild build)
        {
            this.tuning = tuning;
            SetBuild(build);
        }

        public MantisMoveState State { get; private set; }
        /// <summary>Highest horizontal speed, in m/s, the body may have this tick.</summary>
        public float HorizontalSpeedCap { get; private set; }
        /// <summary>Vertical speed, in m/s, the body should have. Positive only while a hop is rising.</summary>
        public float VerticalVelocity { get; private set; }
        public float AirTime { get; private set; }
        public float HopCooldownRemaining => hopCooldown;
        public bool CanGlide { get; private set; }
        public float TurnRateDegrees => turnRate;
        public bool IsAirborne => State == MantisMoveState.Hopping || State == MantisMoveState.Falling || State == MantisMoveState.Gliding;

        /// <summary>Swaps the worn parts (a new life or a rebuilt loadout) and returns the body to the ground.</summary>
        public void SetBuild(PartBuild build)
        {
            CanGlide = build != null && build.HasAbility(PartAbility.Glide);
            float flySpeed = build != null ? build.StatMultiplier(Stat.FlySpeed) : 1f;
            glideSpeed = tuning.GlideForwardSpeed * flySpeed;
            turnRate = tuning.TurnRateDegrees * (build != null ? build.StatMultiplier(Stat.TurnSpeed) : 1f);
            State = MantisMoveState.Grounded;
            HorizontalSpeedCap = tuning.WalkSpeed;
            VerticalVelocity = 0f;
            AirTime = 0f;
            hopCooldown = 0f;
            hopped = false;
        }

        /// <param name="moveMagnitude">0 to 1, how hard the player pushes the stick.</param>
        /// <param name="jumpPressed">True only on the tick the jump was pressed.</param>
        /// <param name="glideHeld">True while the glide input is down.</param>
        /// <param name="grounded">The caller's physics report of floor contact.</param>
        public void Tick(float deltaTime, float moveMagnitude, bool jumpPressed, bool glideHeld, bool grounded)
        {
            if (!MantisMath.IsValidDelta(deltaTime)) return;

            if (hopCooldown > 0f)
            {
                hopCooldown -= deltaTime;
                if (hopCooldown < 0f) hopCooldown = 0f;
            }

            bool inLiftOff = IsAirborne && AirTime < tuning.HopLiftOffSeconds;
            if (grounded && !inLiftOff)
            {
                TickGrounded(MantisMath.Clamp01(moveMagnitude), jumpPressed);
                return;
            }

            TickAirborne(deltaTime, glideHeld);
        }

        private void TickGrounded(float move, bool jumpPressed)
        {
            AirTime = 0f;
            VerticalVelocity = 0f;
            hopped = false;
            if (jumpPressed && hopCooldown <= 0f)
            {
                State = MantisMoveState.Hopping;
                VerticalVelocity = tuning.HopImpulse;
                HorizontalSpeedCap = tuning.HopForwardSpeed;
                hopCooldown = tuning.HopCooldown;
                hopped = true;
                return;
            }

            State = move > 0f ? MantisMoveState.Walking : MantisMoveState.Grounded;
            HorizontalSpeedCap = tuning.WalkSpeed;
        }

        private void TickAirborne(float deltaTime, bool glideHeld)
        {
            if (!IsAirborne)
            {
                // Walked off an edge: a fall, not a hop, and it starts with no upward speed.
                State = MantisMoveState.Falling;
                VerticalVelocity = 0f;
            }

            AirTime += deltaTime;

            // A glide starts only once the body is no longer rising, so it can never convert a hop into extra height.
            if (State == MantisMoveState.Gliding)
            {
                if (!glideHeld || !CanGlide) State = hopped ? MantisMoveState.Hopping : MantisMoveState.Falling;
            }
            else if (glideHeld && CanGlide && VerticalVelocity <= 0f)
            {
                State = MantisMoveState.Gliding;
            }

            if (State == MantisMoveState.Gliding)
            {
                VerticalVelocity = -tuning.GlideSinkRate;
                HorizontalSpeedCap = glideSpeed;
                return;
            }

            VerticalVelocity -= tuning.Gravity * deltaTime;
            if (AirTime >= tuning.HopAirTimeCap && VerticalVelocity > 0f) VerticalVelocity = 0f;
            HorizontalSpeedCap = tuning.HopForwardSpeed;
        }
    }
}
