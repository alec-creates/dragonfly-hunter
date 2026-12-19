using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>The creature editor's test-drive clips.</summary>
    public enum CreatureAnimationClip
    {
        /// <summary>No animation: the exact blueprint pose.</summary>
        None,
        Idle,
        Walk,
        Fly,
        Bite,
    }

    /// <summary>
    /// A small offset on top of a rest pose: a position (in body-scale units for the body, part-scale units for a
    /// part) and an Euler rotation in degrees, both in the local frame of whatever it is applied to.
    /// </summary>
    public readonly struct CreaturePoseOffset
    {
        public static readonly CreaturePoseOffset Identity = new CreaturePoseOffset(Vector3.zero, Vector3.zero);

        public CreaturePoseOffset(Vector3 position, Vector3 euler)
        {
            Position = position;
            Euler = euler;
        }

        public Vector3 Position { get; }

        public Vector3 Euler { get; }

        public bool IsIdentity => Position == Vector3.zero && Euler == Vector3.zero;

        /// <summary>The same offset seen on the reflected copy of a mirrored pair (x position and y/z turns flip).</summary>
        public CreaturePoseOffset Mirrored() => new CreaturePoseOffset(new Vector3(-Position.x, Position.y, Position.z), new Vector3(Euler.x, -Euler.y, -Euler.z));
    }

    /// <summary>
    /// Procedural poses for the creature editor's Animate tab, as pure functions of the clip and the time, so any
    /// player-made creature animates without authored clips. <see cref="Body"/> moves the whole creature;
    /// <see cref="Part"/> turns one placed part round its attachment pivot by its slot: wings flap, legs stride, mouths
    /// snap. Every offset stays inside <see cref="MaxBodyLift"/>, <see cref="MaxBodyAngle"/> and
    /// <see cref="MaxPartAngle"/>; <see cref="CreatureAnimationClip.None"/> is always the identity, so leaving the
    /// Animate tab restores the exact blueprint pose.
    /// </summary>
    public static class CreatureAnimationPose
    {
        /// <summary>Largest body offset along any axis, in body-scale units.</summary>
        public const float MaxBodyLift = 0.6f;
        /// <summary>Largest body turn on any axis, in degrees.</summary>
        public const float MaxBodyAngle = 20f;
        /// <summary>Largest part turn on any axis, in degrees.</summary>
        public const float MaxPartAngle = 70f;
        /// <summary>Largest part offset along any axis, in part-scale units.</summary>
        public const float MaxPartShift = 0.05f;

        public const float WalkStepsPerSecond = 1.6f;
        public const float FlapsPerSecond = 9f;
        public const float BiteSeconds = 1.1f;
        /// <summary>How far the Fly clip lifts the body off the editor plinth, in body-scale units.</summary>
        public const float FlyHoverLift = 0.35f;

        /// <summary>The whole creature's offset at <paramref name="time"/> seconds into <paramref name="clip"/>.</summary>
        public static CreaturePoseOffset Body(CreatureAnimationClip clip, float time)
        {
            float t = SafeTime(time);
            switch (clip)
            {
                case CreatureAnimationClip.Idle:
                {
                    float breathe = Mathf.Sin(t * Mathf.PI * 2f * 0.45f);
                    return new CreaturePoseOffset(new Vector3(0f, 0.025f * breathe, 0f), new Vector3(1.2f * breathe, 0f, 0f));
                }
                case CreatureAnimationClip.Walk:
                {
                    float step = t * Mathf.PI * 2f * WalkStepsPerSecond;
                    float bob = Mathf.Abs(Mathf.Sin(step));
                    return new CreaturePoseOffset(new Vector3(0.02f * Mathf.Sin(step), 0.035f * bob, 0f),
                        new Vector3(0f, 4f * Mathf.Sin(step), 3f * Mathf.Sin(step)));
                }
                case CreatureAnimationClip.Fly:
                {
                    float hover = Mathf.Sin(t * Mathf.PI * 2f * 0.7f);
                    float buzz = Mathf.Sin(t * Mathf.PI * 2f * FlapsPerSecond);
                    return new CreaturePoseOffset(new Vector3(0f, FlyHoverLift + 0.06f * hover + 0.008f * buzz, 0f),
                        new Vector3(-6f + 2f * hover, 0f, 2.5f * Mathf.Sin(t * Mathf.PI * 2f * 0.35f)));
                }
                case CreatureAnimationClip.Bite:
                {
                    float lunge = BiteLunge(t);
                    return new CreaturePoseOffset(new Vector3(0f, -0.02f * lunge, 0.18f * lunge), new Vector3(10f * lunge, 0f, 0f));
                }
                default:
                    return CreaturePoseOffset.Identity;
            }
        }

        /// <summary>
        /// One placed part's offset round its attachment pivot. <paramref name="spineT"/> (0 tail, 1 head) staggers
        /// legs and wings along the body; <paramref name="mirrorCopy"/> is true for the reflected half of a pair (its
        /// turn is mirrored and, for walking legs, half a stride out of step).
        /// </summary>
        public static CreaturePoseOffset Part(CreatureAnimationClip clip, PartSlot slot, float time, float spineT, bool mirrorCopy)
        {
            float t = SafeTime(time);
            float along = Mathf.Clamp01(float.IsNaN(spineT) ? 0.5f : spineT);
            CreaturePoseOffset pose = PartRaw(clip, slot, t, along, mirrorCopy);
            return mirrorCopy ? pose.Mirrored() : pose;
        }

        private static CreaturePoseOffset PartRaw(CreatureAnimationClip clip, PartSlot slot, float t, float along, bool mirrorCopy)
        {
            switch (clip)
            {
                case CreatureAnimationClip.Idle:
                {
                    // A slow sway with a quick twitch now and then.
                    float sway = Mathf.Sin(t * 1.7f + along * 4f);
                    float twitch = Twitch(t * 0.6f + along * 3.1f);
                    switch (slot)
                    {
                        case PartSlot.Wings: return Turn(0f, 0f, 3f * sway + 8f * twitch);
                        case PartSlot.Eyes: return Turn(4f * twitch, 6f * sway, 0f);
                        case PartSlot.Mouth: return Turn(5f * Mathf.Max(0f, sway), 0f, 0f);
                        case PartSlot.Forelegs: return Turn(3f * sway, 0f, 0f);
                        case PartSlot.Abdomen: return Turn(2f * sway, 3f * Mathf.Sin(t * 1.1f), 0f);
                        default: return CreaturePoseOffset.Identity;
                    }
                }
                case CreatureAnimationClip.Walk:
                {
                    // Alternate sides, and ripple from the back to the front.
                    float phase = t * Mathf.PI * 2f * WalkStepsPerSecond + along * Mathf.PI * 1.5f + (mirrorCopy ? Mathf.PI : 0f);
                    float stride = Mathf.Sin(phase);
                    float lift = Mathf.Max(0f, Mathf.Cos(phase));
                    switch (slot)
                    {
                        case PartSlot.Forelegs: return new CreaturePoseOffset(new Vector3(0f, 0.02f * lift, 0f), new Vector3(-28f * stride, 0f, -10f * lift));
                        case PartSlot.Wings: return Turn(0f, 0f, 4f * Mathf.Sin(phase * 0.5f));
                        case PartSlot.Eyes: return Turn(0f, 3f * stride, 0f);
                        case PartSlot.Mouth: return Turn(3f * stride, 0f, 0f);
                        case PartSlot.Abdomen: return Turn(0f, 6f * stride, 0f);
                        default: return CreaturePoseOffset.Identity;
                    }
                }
                case CreatureAnimationClip.Fly:
                {
                    float flap = Mathf.Sin(t * Mathf.PI * 2f * FlapsPerSecond + along * Mathf.PI);
                    switch (slot)
                    {
                        case PartSlot.Wings: return Turn(4f * Mathf.Cos(t * Mathf.PI * 2f * FlapsPerSecond + along * Mathf.PI), 0f, 50f * flap);
                        case PartSlot.Forelegs: return Turn(35f, 0f, -12f);
                        case PartSlot.Abdomen: return Turn(-6f + 3f * Mathf.Sin(t * 4f), 0f, 0f);
                        case PartSlot.Eyes: return Turn(0f, 2f * Mathf.Sin(t * 3f), 0f);
                        default: return CreaturePoseOffset.Identity;
                    }
                }
                case CreatureAnimationClip.Bite:
                {
                    float lunge = BiteLunge(t);
                    float snap = BiteSnap(t);
                    switch (slot)
                    {
                        case PartSlot.Mouth: return new CreaturePoseOffset(new Vector3(0f, 0f, 0.03f * snap), new Vector3(-35f * snap, 0f, 0f));
                        case PartSlot.Forelegs: return new CreaturePoseOffset(new Vector3(0f, 0.03f * lunge, 0f), new Vector3(-60f * lunge, 0f, -15f * lunge));
                        case PartSlot.Wings: return Turn(0f, 0f, 10f * lunge);
                        case PartSlot.Eyes: return Turn(-4f * lunge, 0f, 0f);
                        case PartSlot.Abdomen: return Turn(8f * lunge, 0f, 0f);
                        default: return CreaturePoseOffset.Identity;
                    }
                }
                default:
                    return CreaturePoseOffset.Identity;
            }
        }

        /// <summary>0 at rest, up to 1 at full reach: wind back a little, strike fast, ease home, pause.</summary>
        public static float BiteLunge(float time)
        {
            float p = Mathf.Repeat(SafeTime(time), BiteSeconds) / BiteSeconds;
            if (p < 0.2f) return -0.25f * Smooth(p / 0.2f);
            if (p < 0.32f) return Mathf.Lerp(-0.25f, 1f, Smooth((p - 0.2f) / 0.12f));
            if (p < 0.45f) return 1f;
            if (p < 0.8f) return 1f - Smooth((p - 0.45f) / 0.35f);
            return 0f;
        }

        /// <summary>Mandibles: open on the wind-up, snap shut at full reach (1 open, -0.3 clenched, 0 rest).</summary>
        public static float BiteSnap(float time)
        {
            float p = Mathf.Repeat(SafeTime(time), BiteSeconds) / BiteSeconds;
            if (p < 0.28f) return Smooth(p / 0.28f);
            if (p < 0.36f) return Mathf.Lerp(1f, -0.3f, Smooth((p - 0.28f) / 0.08f));
            if (p < 0.6f) return -0.3f;
            if (p < 0.8f) return Mathf.Lerp(-0.3f, 0f, Smooth((p - 0.6f) / 0.2f));
            return 0f;
        }

        private static CreaturePoseOffset Turn(float x, float y, float z) => new CreaturePoseOffset(Vector3.zero, new Vector3(x, y, z));

        // A short blip (0..1) about once every two units of time.
        private static float Twitch(float x)
        {
            float p = Mathf.Repeat(x, 2f);
            return p < 0.15f ? Mathf.Sin(p / 0.15f * Mathf.PI) : 0f;
        }

        private static float Smooth(float x)
        {
            x = Mathf.Clamp01(x);
            return x * x * (3f - 2f * x);
        }

        private static float SafeTime(float time) => float.IsNaN(time) || float.IsInfinity(time) ? 0f : Mathf.Max(0f, time);
    }
}
