namespace DragonflyHunter.Core
{
    /// <summary>
    /// Ground and air numbers for a mantis: a slow walker that hops, and only glides with the right wings.
    /// Every value is a tuning guess; the design doc gives no figures beyond "slow". Plain values, read from
    /// <see cref="MantisSettings"/> in play and built by hand in tests.
    /// </summary>
    public readonly struct MantisMoveTuning
    {
        /// <summary>Walk 3.2 m/s against the dragonfly's 9 m/s cruise, so a mantis wins by waiting, not chasing.</summary>
        public static readonly MantisMoveTuning Default = new MantisMoveTuning(
            walkSpeed: 3.2f, turnRateDegrees: 220f, hopImpulse: 7f, hopForwardSpeed: 5.5f, hopCooldown: 1.2f,
            hopAirTimeCap: 1f, gravity: 20f, hopLiftOffSeconds: 0.1f, glideForwardSpeed: 4.5f, glideSinkRate: 2f);

        public readonly float WalkSpeed;
        public readonly float TurnRateDegrees;
        /// <summary>Upward speed at take-off, in m/s.</summary>
        public readonly float HopImpulse;
        public readonly float HopForwardSpeed;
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
            float hopAirTimeCap, float gravity, float hopLiftOffSeconds, float glideForwardSpeed, float glideSinkRate)
        {
            WalkSpeed = MantisMath.AtLeast(walkSpeed, 0.1f);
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
