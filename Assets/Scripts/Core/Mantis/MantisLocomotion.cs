namespace DragonflyHunter.Core
{
    /// <summary>
    /// Mantis movement rules: a quick walk, a sprint, a slow stalk, a cooldown-gated pounce (a fast forward-and-up burst, the "hop"
    /// of the tuning), and a glide that exists only with a part granting <see cref="PartAbility.Glide"/>. There is no
    /// flight and no sustained climb: upward speed comes from a pounce alone, is cut at
    /// <see cref="MantisMoveTuning.HopAirTimeCap"/>, and a glide always sinks. Walking off an edge keeps the ground speed
    /// it left with; only a pounce carries the burst speed. The caller (host or owner)
    /// feeds input and the grounded flag from its physics and applies the outputs. Deterministic: no clock, no scene reads.
    /// Glide speed is scaled by the build's <see cref="Stat.FlySpeed"/> multiplier (which already holds the wing parts and
    /// the 20% floor); only the ability flag matters for whether a glide happens, so a foreign 0.75x strength is irrelevant.
    /// </summary>
    public sealed class MantisLocomotion
    {
        /// <summary>A gap under the body that grows by this many metres is a hover, not a wobble.</summary>
        private const float GapSlack = 0.02f;

        private readonly MantisMoveTuning tuning;
        private float glideSpeed;
        private float turnRate;
        private float hopCooldown;
        private bool hopped;
        private float groundSpeed;
        private float settledGap;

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
        /// <summary>A pounce pressed now would leap: on the ground, with the cooldown over.</summary>
        public bool CanPounce => hopCooldown <= 0f && !IsAirborne;
        public bool CanGlide { get; private set; }
        public float TurnRateDegrees => turnRate;
        public bool IsAirborne => State == MantisMoveState.Hopping || State == MantisMoveState.Falling || State == MantisMoveState.Gliding;
        /// <summary>True through a pounce's flight (not a glide or a fall): the body bursts forward even with the stick idle.</summary>
        public bool IsPouncing => State == MantisMoveState.Hopping && hopped;
        /// <summary>True while grounded and sprinting this tick.</summary>
        public bool IsSprinting { get; private set; }
        /// <summary>True while grounded and creeping this tick.</summary>
        public bool IsStalking { get; private set; }
        /// <summary>Seconds the body has stood on the ground without walking; 0 while it moves or is in the air.</summary>
        public float RestSeconds { get; private set; }

        /// <summary>Swaps the parts behind its stats (a new life) and returns the body to the ground.</summary>
        public void SetBuild(PartBuild build)
        {
            CanGlide = build != null && build.HasAbility(PartAbility.Glide);
            float flySpeed = build != null ? build.StatMultiplier(Stat.FlySpeed) : 1f;
            glideSpeed = tuning.GlideForwardSpeed * flySpeed;
            turnRate = tuning.TurnRateDegrees * (build != null ? build.StatMultiplier(Stat.TurnSpeed) : 1f);
            State = MantisMoveState.Grounded;
            HorizontalSpeedCap = tuning.WalkSpeed;
            groundSpeed = tuning.WalkSpeed;
            VerticalVelocity = 0f;
            AirTime = 0f;
            hopCooldown = 0f;
            hopped = false;
            IsSprinting = false;
            IsStalking = false;
            RestSeconds = 0f;
            settledGap = 0f;
        }

        /// <summary>
        /// Tells a standing body how far above its rest height it is, before each <see cref="Tick(float, float, bool, bool, bool)"/>.
        /// When the gap grows (it turned across a slope, or what it stood on went away) it settles again instead of hovering.
        /// Judged against the smallest gap since, because rough ground never measures exactly 0.
        /// </summary>
        public void NoteFloorGap(float gap)
        {
            if (gap > settledGap + GapSlack) RestSeconds = 0f;
            else if (gap >= settledGap) return;
            settledGap = gap;
        }

        /// <param name="moveMagnitude">
        /// 0 to 1, how hard the player pushes the stick. On the ground, a push that asks for no more than
        /// <see cref="MantisRules.StillSpeed"/> counts as none.
        /// </param>
        /// <param name="jumpPressed">True only on the tick the jump was pressed.</param>
        /// <param name="glideHeld">True while the glide input is down.</param>
        /// <param name="grounded">The caller's physics report of floor contact.</param>
        public void Tick(float deltaTime, float moveMagnitude, bool jumpPressed, bool glideHeld, bool grounded) =>
            Tick(deltaTime, moveMagnitude, jumpPressed, glideHeld, grounded, false);

        /// <param name="sprintHeld">True while the sprint input is down. Only counts on the ground while moving.</param>
        /// <param name="stalkHeld">True while the stalk input is down. Wins over the sprint; only counts on the ground while moving.</param>
        public void Tick(float deltaTime, float moveMagnitude, bool jumpPressed, bool glideHeld, bool grounded, bool sprintHeld,
            bool stalkHeld = false)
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
                TickGrounded(MantisMath.Clamp01(moveMagnitude), jumpPressed, sprintHeld, stalkHeld);
                RestSeconds = State == MantisMoveState.Grounded ? RestSeconds + deltaTime : 0f;
                return;
            }

            IsSprinting = false;
            IsStalking = false;
            RestSeconds = 0f;
            TickAirborne(deltaTime, glideHeld);
        }

        private void TickGrounded(float move, bool jumpPressed, bool sprintHeld, bool stalkHeld)
        {
            AirTime = 0f;
            VerticalVelocity = 0f;
            hopped = false;
            IsSprinting = false;
            IsStalking = false;
            if (jumpPressed && hopCooldown <= 0f)
            {
                State = MantisMoveState.Hopping;
                VerticalVelocity = tuning.HopImpulse;
                HorizontalSpeedCap = tuning.HopForwardSpeed;
                hopCooldown = tuning.HopCooldown;
                hopped = true;
                return;
            }

            float cap = stalkHeld ? tuning.StalkSpeed : sprintHeld ? tuning.SprintSpeed : tuning.WalkSpeed;
            // A push too light to leave stillness is no push: as a walk it would press the body down and slide it off a slope
            // while it still counts as hidden.
            bool walks = move * cap > MantisRules.StillSpeed;
            State = walks ? MantisMoveState.Walking : MantisMoveState.Grounded;
            IsStalking = stalkHeld && walks;
            IsSprinting = sprintHeld && walks && !stalkHeld;
            HorizontalSpeedCap = walks ? cap : tuning.WalkSpeed;
            groundSpeed = HorizontalSpeedCap;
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
            HorizontalSpeedCap = hopped ? tuning.HopForwardSpeed : groundSpeed;
        }
    }
}
