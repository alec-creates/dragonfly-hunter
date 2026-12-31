namespace DragonflyHunter.Core
{
    /// <summary>
    /// Ground and air numbers for a mantis: a quick, predatory walker with a sprint and an explosive pounce (the hop
    /// fields), that only glides with the right wings. Every value is a tuning guess. Plain values, read from
    /// <see cref="MantisSettings"/> in play and built by hand in tests.
    /// </summary>
    public readonly struct MantisMoveTuning
    {
        /// <summary>
        /// Walk 5.4 m/s and sprint 7.6 against the dragonfly's 9 m/s cruise: a mantis is fast on foot and closes gaps with a
        /// 12 m/s pounce (about 1.2 m up and 7 m along), every 1.8 s. Its 1.8 m/s stalk is a third of the walk: slow
        /// enough to keep most of its camouflage (<see cref="MantisCamouflageTuning.StalkSpeed"/>).
        /// </summary>
        public static readonly MantisMoveTuning Default = new MantisMoveTuning(
            walkSpeed: 5.4f, turnRateDegrees: 540f, hopImpulse: 8f, hopForwardSpeed: 12f, hopCooldown: 1.8f,
            hopAirTimeCap: 1f, gravity: 26f, hopLiftOffSeconds: 0.1f, glideForwardSpeed: 4.5f, glideSinkRate: 2f,
            sprintSpeed: 7.6f, stalkSpeed: 1.8f);

        /// <summary>Sprint speed when none is given: this many times the walk.</summary>
        public const float DefaultSprintRatio = 1.4f;
        /// <summary>Stalk speed when none is given: this share of the walk.</summary>
        public const float DefaultStalkRatio = 1f / 3f;

        public readonly float WalkSpeed;
        /// <summary>Ground speed while the sprint is held. Never below the walk.</summary>
        public readonly float SprintSpeed;
        /// <summary>Ground speed while stalking (creeping low). Never above the walk.</summary>
        public readonly float StalkSpeed;
        public readonly float TurnRateDegrees;
        /// <summary>Upward speed at pounce take-off, in m/s.</summary>
        public readonly float HopImpulse;
        /// <summary>Horizontal speed through a pounce, in m/s: the burst that closes a gap.</summary>
        public readonly float HopForwardSpeed;
        /// <summary>Seconds between pounces.</summary>
        public readonly float HopCooldown;
        /// <summary>After this many seconds airborne an upward velocity is cut to zero, so a hop can never become sustained climb.</summary>
        public readonly float HopAirTimeCap;
        public readonly float Gravity;
        /// <summary>Seconds after take-off in which a grounded report is ignored, since the body may still be touching the floor.</summary>
        public readonly float HopLiftOffSeconds;
        /// <summary>Glide speed before wing parts scale it.</summary>
        public readonly float GlideForwardSpeed;
        /// <summary>Fall speed while gliding, in m/s. Never negative, so a glide only ever loses height.</summary>
        public readonly float GlideSinkRate;

        public MantisMoveTuning(
            float walkSpeed, float turnRateDegrees, float hopImpulse, float hopForwardSpeed, float hopCooldown,
            float hopAirTimeCap, float gravity, float hopLiftOffSeconds, float glideForwardSpeed, float glideSinkRate,
            float sprintSpeed = 0f, float stalkSpeed = 0f)
        {
            WalkSpeed = MantisMath.AtLeast(walkSpeed, 0.1f);
            // 0 (or anything at or under the walk) means "not given": a sprint is always at least the walk.
            SprintSpeed = sprintSpeed > WalkSpeed ? sprintSpeed : WalkSpeed * DefaultSprintRatio;
            StalkSpeed = !(stalkSpeed > 0f) ? WalkSpeed * DefaultStalkRatio : stalkSpeed < WalkSpeed ? stalkSpeed : WalkSpeed;
            TurnRateDegrees = MantisMath.AtLeast(turnRateDegrees, 1f);
            HopImpulse = MantisMath.AtLeast(hopImpulse, 0f);
            HopForwardSpeed = MantisMath.AtLeast(hopForwardSpeed, 0.1f);
            HopCooldown = MantisMath.AtLeast(hopCooldown, 0f);
            HopAirTimeCap = MantisMath.AtLeast(hopAirTimeCap, 0.1f);
            Gravity = MantisMath.AtLeast(gravity, 0.1f);
            // At least one frame, or a host still reporting grounded on the next tick would cancel every hop.
            HopLiftOffSeconds = MantisMath.AtLeast(hopLiftOffSeconds, 0.02f);
            GlideForwardSpeed = MantisMath.AtLeast(glideForwardSpeed, 0.1f);
            GlideSinkRate = MantisMath.AtLeast(glideSinkRate, 0.1f);
        }
    }
}
