using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>One solved leg: hip on the body, a raised knee, and the foot, all in the space the solver was given.</summary>
    public readonly struct CreatureLegPose
    {
        public CreatureLegPose(Vector3 hip, Vector3 knee, Vector3 foot, bool planted, bool overReach)
        {
            Hip = hip;
            Knee = knee;
            Foot = foot;
            Planted = planted;
            OverReach = overReach;
        }

        /// <summary>Where the leg leaves the body (the part's attachment point).</summary>
        public Vector3 Hip { get; }

        /// <summary>The joint between the upper and lower leg, bent up and out like an insect's.</summary>
        public Vector3 Knee { get; }

        /// <summary>The tip of the leg.</summary>
        public Vector3 Foot { get; }

        /// <summary>True when the foot rests on the ground plane.</summary>
        public bool Planted { get; }

        /// <summary>True when the hip is so high that even <see cref="CreatureLegGrounding.MaxLength"/> cannot reach the floor (the leg hangs).</summary>
        public bool OverReach { get; }

        /// <summary>Straight-line distance from hip to foot.</summary>
        public float Reach => Vector3.Distance(Hip, Foot);

        /// <summary>Length of the upper leg (hip to knee).</summary>
        public float Femur => Vector3.Distance(Hip, Knee);

        /// <summary>Length of the lower leg (knee to foot).</summary>
        public float Tibia => Vector3.Distance(Knee, Foot);
    }

    /// <summary>
    /// Auto-grounding for creature editor legs: every leg reaches from its attachment point on the body down to the editor
    /// ground plane, stretching or shortening as the body pegs are raised or lowered. The foot sits out to the side of the
    /// hip (splay grows with height) so the leg reads as a strut; its reach is held between <see cref="MinLength"/> and
    /// <see cref="MaxLength"/> times the leg's size by widening or narrowing that splay, so legs never collapse to a dot or
    /// fly off as long sticks. A body dragged below <see cref="MinClearance"/> keeps its feet planted on the ground (the
    /// legs just splay flat). Only a hip higher than <see cref="MaxLength"/> above the ground lets the foot hang. The knee
    /// rises above the hip-to-foot line so the two segments always join. Pure maths: the y axis is up.
    /// </summary>
    public static class CreatureLegGrounding
    {
        /// <summary>Shortest hip-to-foot reach, in leg-size units.</summary>
        public const float MinLength = 0.22f;
        /// <summary>Longest hip-to-foot reach, in leg-size units; above this the foot leaves the ground.</summary>
        public const float MaxLength = 4f;
        /// <summary>Hip height above the ground (in leg-size units) below which the body counts as squatting.</summary>
        public const float MinClearance = 0.12f;
        /// <summary>Sideways foot splay per unit of hip height.</summary>
        public const float SplayPerHeight = 0.55f;
        /// <summary>Smallest and largest sideways splay, in leg-size units.</summary>
        public const float MinSplay = 0.08f;
        public const float MaxSplay = 0.9f;
        /// <summary>Each segment is this much longer than half the reach, which sets how high the knee bends.</summary>
        public const float KneeSlack = 1.18f;

        /// <summary>
        /// Solves a leg from <paramref name="hip"/> to the plane y = <paramref name="groundY"/>. <paramref name="outward"/>
        /// points away from the body at the hip (only its horizontal part is used; when it is vertical,
        /// <paramref name="side"/> picks the splay direction). <paramref name="legSize"/> is the leg's world size unit
        /// (body scale times part scale). <paramref name="stepForward"/> slides the foot along the horizontal
        /// <paramref name="forward"/> and <paramref name="stepLift"/> raises it off the ground (both in leg-size units),
        /// for a walk cycle; with both 0 the foot lands exactly on the ground.
        /// </summary>
        public static CreatureLegPose Solve(Vector3 hip, Vector3 outward, Vector3 forward, float groundY, float legSize,
            float stepForward = 0f, float stepLift = 0f, Vector3 side = default)
        {
            float size = float.IsNaN(legSize) || legSize <= 1e-4f ? 1e-4f : legSize;
            Vector3 flatForward = Flat(forward);
            if (flatForward.sqrMagnitude < 1e-8f) flatForward = Vector3.forward;
            flatForward.Normalize();
            Vector3 flatOut = Flat(outward);
            if (flatOut.sqrMagnitude < 1e-6f) flatOut = Flat(side);
            if (flatOut.sqrMagnitude < 1e-6f) flatOut = Vector3.Cross(Vector3.up, flatForward);
            // Splay is purely sideways: forward motion belongs to the walk step, never to the rest stance.
            flatOut = Vector3.ProjectOnPlane(flatOut, flatForward);
            if (flatOut.sqrMagnitude < 1e-8f) flatOut = Vector3.Cross(Vector3.up, flatForward);
            flatOut.Normalize();

            float drop = hip.y - groundY;
            float minLength = MinLength * size, maxLength = MaxLength * size;
            bool overReach = drop > maxLength;

            float splay = Mathf.Clamp(Mathf.Max(drop, MinClearance * size) * SplayPerHeight, MinSplay * size, MaxSplay * size);
            float reach = Mathf.Sqrt(drop * drop + splay * splay);
            if (reach < minLength) splay = Mathf.Sqrt(Mathf.Max(0f, minLength * minLength - drop * drop));
            else if (reach > maxLength) splay = Mathf.Sqrt(Mathf.Max(0f, maxLength * maxLength - drop * drop));

            Vector3 foot;
            bool planted;
            if (overReach)
            {
                // Out of reach: hang straight down at full length rather than tearing off the body.
                foot = hip + Vector3.down * maxLength;
                planted = false;
            }
            else
            {
                foot = new Vector3(hip.x, groundY, hip.z) + flatOut * splay;
                planted = true;
            }

            float step = Finite(stepForward) * size;
            float lift = Mathf.Max(0f, Finite(stepLift)) * size;
            if (step != 0f || lift > 0f)
            {
                foot += flatForward * step + Vector3.up * lift;
                planted = planted && lift <= 1e-6f;
            }

            return new CreatureLegPose(hip, Knee(hip, foot, flatOut), foot, planted, overReach);
        }

        /// <summary>The knee of a two-segment leg from <paramref name="hip"/> to <paramref name="foot"/>, bent up and outward.</summary>
        public static Vector3 Knee(Vector3 hip, Vector3 foot, Vector3 outward)
        {
            Vector3 span = foot - hip;
            float reach = span.magnitude;
            Vector3 mid = (hip + foot) * 0.5f;
            if (reach < 1e-6f) return mid;
            Vector3 dir = span / reach;
            Vector3 bendHint = Vector3.up + Flat(outward).normalized * 0.35f;
            Vector3 bend = Vector3.ProjectOnPlane(bendHint, dir);
            if (bend.sqrMagnitude < 1e-8f) bend = Vector3.ProjectOnPlane(Vector3.forward, dir);
            bend.Normalize();
            float half = reach * 0.5f;
            float segment = half * KneeSlack;
            return mid + bend * Mathf.Sqrt(Mathf.Max(0f, segment * segment - half * half));
        }

        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        private static float Finite(float v) => float.IsNaN(v) || float.IsInfinity(v) ? 0f : v;
    }
}
