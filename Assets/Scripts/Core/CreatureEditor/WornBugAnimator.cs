using System.Collections.Generic;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Live motion for a played bug wearing a Creature Editor blueprint, from the same procedural maths as the editor's
    /// Animate tab: <see cref="CreatureAnimationPose"/> for the body and every placed part, <see cref="CreatureWalkGait"/>
    /// for the feet. Each frame <see cref="Tick"/> takes how fast the bug moves and whether it is in the air, and picks
    /// the clip: Fly in the air (placed wings flap faster the faster it flies, legs tuck), Walk on the ground when moving
    /// (legs step in the alternating tripod gait, at a pace that follows the speed), Idle when still (the subtle breathing
    /// bob). Clip changes cross-fade over <see cref="BlendSeconds"/>. Fly's lift off the editor plinth is left out: a bug
    /// in play is already where its flight puts it. Plain C#, no allocation after construction.
    /// </summary>
    public sealed class WornBugAnimator
    {
        /// <summary>The editor stands a creature this far above its floor (the plinth); worn legs reach the same floor.</summary>
        public const float StandHeight = 0.3f;
        /// <summary>A grounded bug moving faster than this (m/s) walks.</summary>
        public const float WalkSpeed = 0.12f;
        /// <summary>A flyer close to the ground and slower than this (m/s) has landed.</summary>
        public const float LandedSpeed = 0.35f;
        /// <summary>Ground speed (m/s) at which the walk plays at its editor pace.</summary>
        public const float ReferenceWalkSpeed = 0.8f;
        /// <summary>Flight speed (m/s) at which wings beat <see cref="MaxFlapBoost"/> faster than in the editor.</summary>
        public const float ReferenceFlightSpeed = 8f;
        public const float MaxFlapBoost = 0.5f;
        public const float MinWalkRate = 0.5f;
        public const float MaxWalkRate = 2.5f;
        public const float BlendSeconds = 0.25f;
        /// <summary>How quickly the measured speed settles, per second (smooths network jitter).</summary>
        public const float SpeedSmoothing = 8f;
        /// <summary>Airborne legs hang this far (leg-size units) under their hips.</summary>
        public const float TuckDrop = 0.55f;

        private readonly PartSlot[] slots;
        private readonly float[] spineTs;
        private readonly bool[] mirrorCopies;
        private readonly Pose[] restPoses;
        private readonly float[] partScales;
        private readonly int[] legRanks;

        private CreatureAnimationClip previous = CreatureAnimationClip.Idle;
        private float previousTime;
        private float time;
        private float blend = 1f;

        public WornBugAnimator(CreatureBlueprint blueprint)
        {
            var placements = new List<PartPlacement>();
            if (blueprint != null) blueprint.ExpandPlacements(placements);
            int count = placements.Count;
            slots = new PartSlot[count];
            spineTs = new float[count];
            mirrorCopies = new bool[count];
            restPoses = new Pose[count];
            partScales = new float[count];
            legRanks = new int[count];

            var legTs = new List<float>();
            var legIndex = new List<int>();
            for (int i = 0; i < count; i++)
            {
                PartPlacement placement = placements[i];
                CatalogPart part = PartCatalog.Get(placement.PartId);
                slots[i] = part != null ? part.Slot : PartSlot.Coloration;
                spineTs[i] = placement.SpineT;
                mirrorCopies[i] = placement.IsMirrorCopy;
                restPoses[i] = CreatureBodyMeshBuilder.PartPose(blueprint.Spine, placement);
                partScales[i] = placement.Scale;
                legRanks[i] = -1;
                if (slots[i] != PartSlot.Forelegs) continue;
                legIndex.Add(i);
                legTs.Add(placement.SpineT);
            }
            var ranks = new List<int>(legTs.Count);
            CreatureWalkGait.RankFrontToBack(legTs, ranks);
            for (int k = 0; k < legIndex.Count; k++) legRanks[legIndex[k]] = ranks[k];
        }

        public int PartCount => slots.Length;

        public PartSlot Slot(int part) => slots[part];

        public bool IsMirrorCopy(int part) => mirrorCopies[part];

        /// <summary>The part's blueprint pose in body space (what the editor shows with no clip).</summary>
        public Pose RestPose(int part) => restPoses[part];

        public float PartScale(int part) => partScales[part];

        /// <summary>A leg's front-to-back pair rank (0 frontmost), or -1 for a part that is not a leg.</summary>
        public int LegRank(int part) => legRanks[part];

        public bool IsLeg(int part) => legRanks[part] >= 0;

        /// <summary>The clip the bug is playing (or blending into).</summary>
        public CreatureAnimationClip Clip { get; private set; } = CreatureAnimationClip.Idle;

        /// <summary>Seconds into <see cref="Clip"/>, scaled by its playback rate.</summary>
        public float ClipTime => time;

        /// <summary>0 just after a clip change, 1 once <see cref="Clip"/> has fully taken over.</summary>
        public float Blend => blend;

        /// <summary>The smoothed speed (m/s) the last <see cref="Tick"/> used.</summary>
        public float Speed { get; private set; }

        /// <summary>
        /// True when the bug should play the air clip: off the ground, or a flyer (<paramref name="canFly"/>) still moving
        /// near it. A flyer near the ground and barely moving has landed.
        /// </summary>
        public static bool IsAirborne(bool canFly, bool nearGround, float speed) =>
            !nearGround || (canFly && speed > LandedSpeed);

        public static CreatureAnimationClip ChooseClip(bool airborne, float speed)
        {
            if (airborne) return CreatureAnimationClip.Fly;
            return speed > WalkSpeed ? CreatureAnimationClip.Walk : CreatureAnimationClip.Idle;
        }

        /// <summary>How fast <paramref name="clip"/>'s time runs at <paramref name="speed"/> m/s (1 = editor pace).</summary>
        public static float PlaybackRate(CreatureAnimationClip clip, float speed)
        {
            float s = Finite(speed);
            switch (clip)
            {
                case CreatureAnimationClip.Walk: return Mathf.Clamp(s / ReferenceWalkSpeed, MinWalkRate, MaxWalkRate);
                case CreatureAnimationClip.Fly: return 1f + MaxFlapBoost * Mathf.Clamp01(s / ReferenceFlightSpeed);
                default: return 1f;
            }
        }

        /// <summary>Advances the motion by <paramref name="deltaTime"/> seconds for a bug moving at <paramref name="speed"/>.</summary>
        public void Tick(float deltaTime, float speed, bool airborne)
        {
            float dt = Mathf.Max(0f, Finite(deltaTime));
            Speed = Mathf.Lerp(Speed, Mathf.Max(0f, Finite(speed)), 1f - Mathf.Exp(-SpeedSmoothing * dt));

            CreatureAnimationClip next = ChooseClip(airborne, Speed);
            if (next != Clip)
            {
                // Swapping back mid-fade carries on from where the fade was instead of jumping.
                bool reversing = next == previous && blend < 1f;
                float fadingTime = previousTime;
                previous = Clip;
                previousTime = time;
                time = reversing ? fadingTime : 0f;
                Clip = next;
                blend = reversing ? 1f - blend : 0f;
            }
            time += dt * PlaybackRate(Clip, Speed);
            previousTime += dt * PlaybackRate(previous, Speed);
            blend = Mathf.Min(1f, blend + dt / BlendSeconds);
        }

        /// <summary>The whole creature's offset now (body-scale units and degrees, round the body's middle).</summary>
        public CreaturePoseOffset BodyOffset => Mix(InPlay(CreatureAnimationPose.Body(previous, previousTime), previous),
            InPlay(CreatureAnimationPose.Body(Clip, time), Clip));

        /// <summary>Part <paramref name="part"/>'s offset round its attachment pivot now.</summary>
        public CreaturePoseOffset PartOffset(int part)
        {
            PartSlot slot = slots[part];
            CreaturePoseOffset from = CreatureAnimationPose.Part(previous, slot, previousTime, spineTs[part], mirrorCopies[part]);
            CreaturePoseOffset to = CreatureAnimationPose.Part(Clip, slot, time, spineTs[part], mirrorCopies[part]);
            return Mix(from, to);
        }

        /// <summary>
        /// Part <paramref name="part"/>'s pose in body space now: its rest pose turned and nudged by <see cref="PartOffset"/>,
        /// with offsets scaled by <paramref name="bodyScale"/> (the editor rig's maths).
        /// </summary>
        public Pose PartPose(int part, float bodyScale)
        {
            Pose rest = restPoses[part];
            CreaturePoseOffset offset = PartOffset(part);
            return new Pose(rest.position + rest.rotation * (offset.Position * bodyScale), rest.rotation * Quaternion.Euler(offset.Euler));
        }

        /// <summary>How much of the pose is the air clip (0 on the ground, 1 in the air): legs tuck by this much.</summary>
        public float AirWeight => Weight(CreatureAnimationClip.Fly);

        /// <summary>
        /// A leg's walk step now (forward and lift, in leg-size units, for <see cref="CreatureLegGrounding.Solve"/>): the
        /// tripod gait while walking, planted otherwise, faded with the clip.
        /// </summary>
        public CreatureFootStep Foot(int part)
        {
            int rank = Mathf.Max(0, legRanks[part]);
            float walk = Weight(CreatureAnimationClip.Walk);
            if (walk <= 0f) return new CreatureFootStep(0f, 0f, false, 0f);
            float walkTime = Clip == CreatureAnimationClip.Walk ? time : previousTime;
            CreatureFootStep step = CreatureWalkGait.Foot(walkTime, rank, mirrorCopies[part]);
            return new CreatureFootStep(step.Forward * walk, step.Lift * walk, step.Swinging, step.Phase);
        }

        /// <summary>The floor height a leg reaches for: the plinth floor on the ground, tucked under the hip in the air.</summary>
        public float LegFloor(float hipY, float plinthFloorY, float legSize) =>
            Mathf.Lerp(plinthFloorY, hipY - TuckDrop * legSize, AirWeight);

        private float Weight(CreatureAnimationClip clip) => (Clip == clip ? blend : 0f) + (previous == clip ? 1f - blend : 0f);

        private CreaturePoseOffset Mix(in CreaturePoseOffset from, in CreaturePoseOffset to)
        {
            if (blend >= 1f) return to;
            return new CreaturePoseOffset(Vector3.Lerp(from.Position, to.Position, blend), Vector3.Lerp(from.Euler, to.Euler, blend));
        }

        // Fly lifts the creature off the editor plinth; in play the flight itself already puts the bug in the air.
        private static CreaturePoseOffset InPlay(in CreaturePoseOffset pose, CreatureAnimationClip clip) =>
            clip == CreatureAnimationClip.Fly
                ? new CreaturePoseOffset(pose.Position - new Vector3(0f, CreatureAnimationPose.FlyHoverLift, 0f), pose.Euler)
                : pose;

        private static float Finite(float value) => float.IsNaN(value) || float.IsInfinity(value) ? 0f : value;
    }
}
