using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// The live marsh's metamorphosis beat: about one and a half seconds that never pauses or blacks out the world.
    /// First the chrysalis charges round the juvenile while the camera eases in (<see cref="ChargeSeconds"/>), then it
    /// bursts: the stage swaps to the adult, which pops up from <see cref="PopStartScale"/> with a little overshoot, the
    /// camera punches and hands over to the adult's chase camera over the rest of the beat. When <see cref="IsDone"/> the
    /// Mutation Snap may open. <see cref="GameSession"/> ticks it; presentation reads the curves. Data and maths only.
    /// </summary>
    public sealed class MoltTransition
    {
        public const float TotalSeconds = 1.5f;
        /// <summary>The burst: the moment the juvenile becomes the adult.</summary>
        public const float ChargeSeconds = 0.6f;
        /// <summary>How long the adult's scale-up pop takes from its first frame.</summary>
        public const float PopSeconds = 0.45f;
        public const float PopStartScale = 0.35f;
        /// <summary>The juvenile camera's distance at the height of the charge, against its usual framing.</summary>
        public const float ZoomInDistance = 0.6f;
        /// <summary>The camera punch at the burst, in metres.</summary>
        public const float BurstPunch = 0.45f;
        /// <summary>Seconds the chrysalis glow takes to fade after the burst.</summary>
        public const float GlowFadeSeconds = 0.3f;

        // easeOutBack's overshoot: about 8 percent past full size before settling.
        private const float Overshoot = 1.4f;

        public float Elapsed { get; private set; }

        /// <summary>True once the burst has happened (the adult is in play).</summary>
        public bool HasBurst => Elapsed >= ChargeSeconds;

        public bool IsDone => Elapsed >= TotalSeconds;

        /// <summary>Seconds the chase camera has to take over from the juvenile camera: from the burst to the end.</summary>
        public static float HandoffSeconds => TotalSeconds - ChargeSeconds;

        /// <summary>
        /// Advances the beat. Returns true on the one tick that crosses the burst, which is when the stage must swap. A
        /// non-finite or negative step changes nothing.
        /// </summary>
        public bool Tick(float deltaTime)
        {
            if (IsDone || float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime <= 0f) return false;
            bool before = HasBurst;
            Elapsed = Mathf.Min(TotalSeconds, Elapsed + deltaTime);
            return !before && HasBurst;
        }

        /// <summary>0 at the start of the charge to 1 at the burst.</summary>
        public float Charge => Mathf.Clamp01(Elapsed / ChargeSeconds);

        /// <summary>The juvenile camera's distance multiplier: eases from 1 in to <see cref="ZoomInDistance"/> by the burst.</summary>
        public float CameraZoom => Mathf.Lerp(1f, ZoomInDistance, Mathf.SmoothStep(0f, 1f, Charge));

        /// <summary>Chrysalis glow, 0 to 1: builds through the charge, peaks at the burst, fades out just after.</summary>
        public float Glow => HasBurst
            ? 1f - Mathf.Clamp01((Elapsed - ChargeSeconds) / GlowFadeSeconds)
            : Charge * Charge;

        /// <summary>0 at the burst to 1 at the end: how far the chase camera has taken over.</summary>
        public float Handoff => HasBurst ? Mathf.Clamp01((Elapsed - ChargeSeconds) / HandoffSeconds) : 0f;

        /// <summary>
        /// The adult's scale <paramref name="secondsSinceShown"/> after it first appeared: <see cref="PopStartScale"/>
        /// easing out past 1 and settling on exactly 1 by <see cref="PopSeconds"/>.
        /// </summary>
        public static float PopScale(float secondsSinceShown)
        {
            if (!(secondsSinceShown > 0f)) return PopStartScale;
            if (secondsSinceShown >= PopSeconds) return 1f;
            float t = secondsSinceShown / PopSeconds - 1f;
            float eased = 1f + (Overshoot + 1f) * t * t * t + Overshoot * t * t;
            return Mathf.LerpUnclamped(PopStartScale, 1f, eased);
        }

        /// <summary>Smooth 0 to 1 ease for a camera blend.</summary>
        public static float Ease(float t) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
    }
}
