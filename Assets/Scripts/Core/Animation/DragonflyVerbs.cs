using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// What a dragonfly's body is busy with, as one weight per act from 0 to 1. Every weight only ever slides toward 0 or 1,
    /// so acts that follow or overlap each other blend and the body never pops. It says when and how much; the animator
    /// says what each act looks like.
    /// </summary>
    public sealed class DragonflyVerbs
    {
        // The squash is over before the eye reads it as a wait: the body is already on its way.
        private const float SquashSeconds = 0.05f;
        // A long chase at top speed is flight, not a dash.
        private const float MaxDashSeconds = 0.9f;
        private const float MinFlareSeconds = 0.3f;
        private const float MaxFlareSeconds = 1.2f;
        private const float SettledSpeed = 0.4f;
        private const float TakeOffSeconds = 0.3f;
        private const float GrabSeconds = 0.14f;
        private const float CarrySeconds = 1.3f;
        private const float ChewStart = 0.3f;
        private const float ChewSeconds = 1.5f;

        private float focus, squash, dash, flare, rest, takeOff, grab, carry, chew, death;
        private bool started;
        private bool wasPerched;
        private float dashAge;
        private float perchAge = float.PositiveInfinity;
        private float catchAge = float.PositiveInfinity;

        public float Focus => Eased(focus);
        /// <summary>The body bunching up as a dash begins.</summary>
        public float Squash => Eased(squash);
        public float Dash => Eased(dash);
        /// <summary>Braking onto a perch.</summary>
        public float Flare => Eased(flare);
        /// <summary>Sitting on a perch.</summary>
        public float Rest => Eased(rest);
        public float TakeOff => Eased(takeOff);
        /// <summary>The legs and head snapping onto prey.</summary>
        public float Grab => Eased(grab);
        public float Carry => Eased(carry);
        public float Chew => Eased(chew);
        public float Death => Eased(death);

        /// <summary>Prey just ended up in the legs.</summary>
        public void Catch() => catchAge = 0f;

        /// <summary>Back to plain flight at once: a new life, or a body that was switched off.</summary>
        public void Reset()
        {
            focus = squash = dash = flare = rest = takeOff = grab = carry = chew = death = 0f;
            dashAge = 0f;
            perchAge = catchAge = float.PositiveInfinity;
            started = false;
        }

        public void Step(bool focusing, bool dashing, bool perched, bool dead, float speed, float dt)
        {
            // Death only ends with a new life, which starts whole.
            if (!dead && death > 0f) Reset();
            if (!started)
            {
                // Already sitting when first seen: no landing to show.
                started = true;
                wasPerched = perched;
                rest = perched ? 1f : 0f;
            }

            perchAge = perched == wasPerched ? perchAge + dt : 0f;
            wasPerched = perched;
            dashAge = dashing ? dashAge + dt : 0f;
            catchAge += dt;

            bool alive = !dead;
            bool settling = perched && perchAge < MaxFlareSeconds && (perchAge < MinFlareSeconds || speed > SettledSpeed);
            bool bunching = dashing && dashAge <= SquashSeconds;
            Slide(ref focus, alive && focusing && !dashing, 0.15f, 0.2f, dt);
            Slide(ref squash, alive && bunching, 0.03f, 0.05f, dt);
            Slide(ref dash, alive && dashing && !bunching && dashAge < MaxDashSeconds, 0.06f, 0.25f, dt);
            Slide(ref flare, alive && settling, 0.12f, 0.25f, dt);
            Slide(ref rest, alive && perched && !settling, 0.35f, 0.12f, dt);
            Slide(ref takeOff, alive && !perched && perchAge < TakeOffSeconds, 0.05f, 0.2f, dt);
            Slide(ref grab, alive && catchAge < GrabSeconds, 0.06f, 0.16f, dt);
            Slide(ref carry, alive && catchAge >= GrabSeconds && catchAge < CarrySeconds, 0.12f, 0.35f, dt);
            Slide(ref chew, alive && catchAge >= ChewStart && catchAge < ChewStart + ChewSeconds, 0.12f, 0.2f, dt);
            Slide(ref death, dead, 0.6f, 0.6f, dt);
        }

        private static void Slide(ref float weight, bool on, float inSeconds, float outSeconds, float dt) =>
            weight = Mathf.MoveTowards(weight, on ? 1f : 0f, dt / (on ? inSeconds : outSeconds));

        private static float Eased(float weight) => weight * weight * (3f - 2f * weight);
    }
}
