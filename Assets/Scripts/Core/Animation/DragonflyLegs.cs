using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Poses a dragonfly's four walking legs when they have knees: folded against the body in flight, a basket round the
    /// prey, planted on a perch, trailing at take-off. Each act is a place for the foot, and the leg bends to reach it.
    /// <see cref="DragonflyVerbs"/> says when. The two forelegs have no knee and stay with the animator.
    /// </summary>
    public sealed class DragonflyLegs
    {
        /// <summary>Where a left foot goes, from its hip, and the way its knee points. The right side mirrors it.</summary>
        private readonly struct Stance
        {
            public readonly Vector3 Foot;
            public readonly Vector3 Knee;

            public Stance(Vector3 foot, Vector3 knee)
            {
                Foot = foot;
                Knee = knee;
            }

            public static Stance Lerp(in Stance a, in Stance b, float t) =>
                new Stance(Vector3.Lerp(a.Foot, b.Foot, t), Vector3.Lerp(a.Knee, b.Knee, t));
        }

        private struct Leg
        {
            public int Upper;
            public int Lower;
            public LegJoints Joints;
        }

        // The landing's acts cross over with a dip between them; the legs must not start to fold in it.
        private const float LowerSeconds = 0.15f;
        /// <summary>How much wider than modelled the feet stand on a perch.</summary>
        private const float PerchSpread = 1.2f;
        /// <summary>The same on a reed tip, where the feet clasp the stem under the body.</summary>
        private const float TipSpread = 0.3f;
        /// <summary>How far a tilted perch moves a foot up or down at most, for a model at scale 1.</summary>
        private const float MaxTilt = 0.12f;

        // Middle leg, then hind leg.
        private static readonly Stance[] Folded =
        {
            new Stance(new Vector3(-0.015f, -0.045f, -0.14f), new Vector3(-0.9f, -0.1f, 0.4f)),
            new Stance(new Vector3(-0.015f, -0.045f, -0.14f), new Vector3(-0.9f, -0.1f, 0.4f)),
        };
        private static readonly Stance[] Snatching =
        {
            new Stance(new Vector3(-0.11f, -0.12f, 0.25f), new Vector3(-1f, 0.2f, 0f)),
            new Stance(new Vector3(-0.10f, -0.16f, 0.28f), new Vector3(-1f, 0.2f, 0f)),
        };
        private static readonly Stance[] Basket =
        {
            new Stance(new Vector3(0.005f, -0.12f, 0.24f), new Vector3(-1f, -0.1f, 0f)),
            new Stance(new Vector3(0.005f, -0.15f, 0.25f), new Vector3(-1f, -0.1f, 0f)),
        };
        private static readonly Stance[] Landing =
        {
            new Stance(new Vector3(-0.12f, -0.22f, 0.09f), new Vector3(-0.6f, 0.7f, 0.4f)),
            new Stance(new Vector3(-0.12f, -0.24f, 0.06f), new Vector3(-0.6f, 0.7f, 0.4f)),
        };
        private static readonly Stance[] Trailing =
        {
            new Stance(new Vector3(-0.05f, -0.20f, -0.18f), new Vector3(-0.4f, 0.2f, 0.9f)),
            new Stance(new Vector3(-0.05f, -0.20f, -0.18f), new Vector3(-0.4f, 0.2f, 0.9f)),
        };
        private static readonly Stance[] Curled =
        {
            new Stance(new Vector3(0.02f, -0.15f, 0.01f), new Vector3(-1f, -0.2f, 0f)),
            new Stance(new Vector3(0.02f, -0.16f, 0.03f), new Vector3(-1f, -0.2f, 0f)),
        };

        private readonly CreatureRig rig;
        private readonly Leg[] legs = new Leg[CreatureJoints.LegCount];
        private float lowered;
        private float settled;

        private DragonflyLegs(CreatureRig rig) => this.rig = rig;

        /// <summary>The split walking legs of <paramref name="rig"/>, or null when it has none.</summary>
        public static DragonflyLegs Find(CreatureRig rig)
        {
            var found = new DragonflyLegs(rig);
            for (int i = 0; i < found.legs.Length; i++)
            {
                int upper = rig.Find(CreatureJoints.LegName(i) + CreatureJoints.UpperSuffix);
                int lower = rig.Find(CreatureJoints.LegName(i) + CreatureJoints.LowerSuffix);
                if (upper < 0 || lower < 0) return null;
                found.legs[i] = new Leg { Upper = upper, Lower = lower, Joints = CreatureJoints.Leg(CreatureKind.Dragonfly, i) };
            }
            return found;
        }

        /// <summary>A new life: nothing is planted.</summary>
        public void Reset() => lowered = settled = 0f;

        /// <summary>Call after the body is posed: the legs hang from it, but planted feet do not follow it.</summary>
        /// <param name="grab">The snatch at prey, 0 to 1. Separate from the verbs because prey can turn out to be somebody else's.</param>
        /// <param name="carry">Holding the prey, 0 to 1.</param>
        /// <param name="perchHeight">Metres from the root down to the surface it sits on.</param>
        /// <param name="perchNormal">Which way that surface faces, in the root's space.</param>
        /// <param name="onTip">It sits on a point, such as a reed's tip.</param>
        public void Pose(DragonflyVerbs verbs, float grab, float carry, float perchHeight, Vector3 perchNormal, bool onTip, float deltaTime)
        {
            float down = verbs.Flare + verbs.Rest;
            if (down > 0f) settled = verbs.Rest / down;
            lowered = Mathf.MoveTowards(lowered, down > 0f ? 1f : 0f, deltaTime / LowerSeconds);
            float standing = lowered * settled * (1f - verbs.TakeOff) * (1f - verbs.Death);
            float catching = Mathf.Clamp01(grab + carry);
            float closed = catching > 0f ? carry / (grab + carry) : 0f;

            for (int i = 0; i < legs.Length; i++)
            {
                int row = CreatureJoints.RowOf(i) - 1;
                // The hind pair keeps its hold on the perch while the others handle the prey.
                float hold = row == 1 ? catching * (1f - standing) : catching;
                float planted = standing * (1f - hold);
                Stance stance = Stance.Lerp(Folded[row], Landing[row], lowered);
                stance = Stance.Lerp(stance, Trailing[row], verbs.TakeOff);
                stance = Stance.Lerp(stance, Folded[row], verbs.Dash);
                stance = Stance.Lerp(stance, Stance.Lerp(Snatching[row], Basket[row], closed), hold);
                stance = Stance.Lerp(stance, Curled[row], verbs.Death);

                LegJoints joints = legs[i].Joints;
                Vector3 mirror = new Vector3(CreatureJoints.IsLeft(i) ? 1f : -1f, 1f, 1f);
                Vector3 hip = rig.BodyPoint(joints.Hip);
                Vector3 foot = rig.BodyPoint(joints.Hip + Vector3.Scale(stance.Foot, mirror));
                if (planted > 0f) foot = Vector3.Lerp(foot, OnPerch(joints.Foot, perchHeight, perchNormal, onTip), planted);
                joints.Reach(hip, foot, rig.BodyRotation * Vector3.Scale(stance.Knee, mirror),
                    out Vector3 knee, out Quaternion upper, out Quaternion lower);
                rig.Place(legs[i].Upper, hip, upper);
                rig.Place(legs[i].Lower, knee, lower);
            }
        }

        /// <summary>The spot on the perch under a modelled foot, in the model's space. The surface stays put as the body grows or leans.</summary>
        private Vector3 OnPerch(Vector3 foot, float perchHeight, Vector3 normal, bool onTip)
        {
            Transform model = rig.Root;
            float size = Mathf.Max(0.01f, model.localScale.x);
            var spot = new Vector3(foot.x * (onTip ? TipSpread : PerchSpread) * size, 0f, foot.z * (onTip ? TipSpread : 1f) * size);
            float tilt = -(normal.x * spot.x + normal.z * spot.z) / Mathf.Max(0.1f, normal.y);
            spot.y = Mathf.Clamp(tilt, -MaxTilt * size, MaxTilt * size) - perchHeight;
            return Quaternion.Inverse(model.localRotation) * (spot - model.localPosition) / size;
        }
    }
}
