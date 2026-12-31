using System.Collections.Generic;
using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Brings an adult mantis to life on every machine, a player's or an NPC's: it walks on its legs, rocks like a leaf as it
    /// stalks, breathes and fidgets at rest, follows prey with its head, stretches through a pounce and curls up when its
    /// player dies. Looks only, and read from what is already shared: how the body moves, the pounce and the stalk flag.
    /// The tell keeps the Model and the forelegs; this moves the other pieces inside the Model, and all but stops while a
    /// tell plays. It runs after the tell, to set the feet against the body the tell just posed.
    /// </summary>
    [DefaultExecutionOrder(10)]
    public sealed class MantisAnimator : MonoBehaviour
    {
        private struct Leg
        {
            public string Name;
            public int Index;
            // A split leg: Index is its upper piece and this the lower one. Null and -1 for a leg in one piece.
            public string LowerName;
            public int LowerIndex;
            public LegJoints Joints;
            public int Row;
            public bool IsLeft;
            // In the model's space, at rest.
            public Vector3 Hip;
            public Vector3 Foot;

            public bool HasKnee => LowerIndex >= 0;
        }

        private const float HushSeconds = 0.06f;
        private const float ReturnSeconds = 0.3f;

        private const float MovingPace = 0.25f;
        private const float StepBlendSeconds = 0.15f;
        /// <summary>Metres from the body's centre to its feet: how far they walk as it turns on the spot.</summary>
        private const float TurnRadius = 0.35f;
        private const float StepLift = 0.13f;
        // How far a leg in one piece gives to keep its foot planted. It has no knee to bend.
        private const float MinLegLength = 0.7f;
        private const float MaxLegLength = 1.25f;
        private const float WalkBob = 0.012f;
        private const float WalkRoll = 2.5f;

        private const float RockHertz = 0.5f;
        private const float RockRoll = 3.5f;
        private const float RockShift = 0.03f;
        /// <summary>An NPC has no stalk flag: creeping this slowly is its stalk.</summary>
        private const float CreepSpeed = 2.2f;
        private const float BlendSeconds = 0.4f;

        private const float BreathHertz = 0.3f;
        private const float ForelegBreath = 1.6f;
        private const float AbdomenBreath = 1.4f;
        private const float AbdomenLagSeconds = 0.03f;
        private const float AbdomenMaxLag = 12f;
        private const float AbdomenCurl = 35f;
        // A split abdomen shares the same swing between the waist and two joints, and curls up tighter.
        private const float WaistShare = 0.5f;
        private const float JointShare = 0.4f;
        private const float JointFollowSeconds = 0.09f;
        private const float WaistCurl = 15f;
        private const float JointCurl = 25f;
        /// <summary>How far out the knees point for each metre up.</summary>
        private const float KneeSplay = 1.2f;

        // A waiting mantis is hiding: its head creeps round, so it is no easier to spot than its body.
        private const float StillHeadRate = 40f;
        private const float MovingHeadRate = 260f;

        /// <summary>From the middle of an antenna to where it joins the head.</summary>
        private static readonly Vector3 AntennaRoot = new Vector3(0f, 0f, -0.11f);

        private const float CrouchDrop = 0.1f;
        private const float WingShiver = 0.3f;
        private const float DeathSeconds = 0.6f;

        private readonly AnimationLod lod = new AnimationLod();
        private readonly BodyMotion motion = new BodyMotion();
        private readonly MantisLeap leap = new MantisLeap();
        private readonly MantisFlightGuess flight = new MantisFlightGuess();
        private readonly List<Leg> legs = new List<Leg>(4);
        private readonly List<int> head = new List<int>(8);
        private readonly List<int> antennae = new List<int>(2);

        private NetworkMantis mantis;
        private MantisIdleBlend idle;
        private Transform model;
        private Vector3 restPosition;
        private Quaternion restRotation;
        private CreatureRig rig;
        private WingFlap wings;
        private MantisGaze gaze;
        private MantisFidget fidget;
        private GaitCycle gait;
        private int headPiece = -1;
        private int abdomen = -1;
        private AbdomenChain tail;
        private FootGround ground;
        private float presence;
        private float stepping;
        private float rocking;
        private float curl;
        private float clock;

        // This frame, shared by the parts of the pose.
        private Quaternion frame;
        // The body's heading alone, and from there into the root's space: an NPC tips its whole root to rear up, not its feet.
        private Quaternion heading;
        private Quaternion headingToRoot;
        private float scale;
        private float halfTravel;
        private float pace;

        /// <summary>
        /// Adds the animator to a dressed body whose Model stands at rest. <paramref name="idle"/> is the way into the
        /// forelegs, which the body's tell keeps.
        /// </summary>
        public static MantisAnimator Ensure(GameObject body, MantisIdleBlend idle)
        {
            if (body.TryGetComponent(out MantisAnimator found)) return found;
            Transform model = body.transform.Find(MantisPlaceholderShape.ModelName);
            if (model == null) return null;
            MantisAnimator made = body.AddComponent<MantisAnimator>();
            made.Begin(model, idle);
            return made;
        }

        /// <summary>The wings of a body that just appeared open out of their folds.</summary>
        public void Unfurl(float seconds) => wings.Unfurl(seconds);

        private void Begin(Transform body, MantisIdleBlend forelegs)
        {
            model = body;
            idle = forelegs;
            restPosition = model.localPosition;
            restRotation = model.localRotation;
            TryGetComponent(out mantis);
            int seed = GetHashCode();
            fidget = new MantisFidget(seed);
            // Mantises that arrive together must not breathe, rock and look around in step.
            float stagger = Mathf.Repeat(seed * 0.618034f, 1f);
            gaze = new MantisGaze(transform, stagger);
            clock = stagger * 10f;
            wings = WingFlap.Ensure(model);
            rig = new CreatureRig(model);
            ground = new FootGround(transform, CreatureJoints.LegCount);
            FindPieces();
        }

        private void OnDisable()
        {
            rig?.Rest();
            tail?.Rest();
            motion.Restart();
        }

        private void FindPieces()
        {
            headPiece = rig.Find("Head");
            abdomen = rig.Find("AbdomenTip");
            // Its pieces were just built when it is first found, so they are at rest.
            if (tail == null && abdomen >= 0) tail = AbdomenChain.Find(rig.PieceAt(abdomen), CreatureKind.Mantis);
            antennae.Clear();
            rig.FindAll("Antenna", antennae);
            head.Clear();
            rig.FindAll("Head", head);
            rig.FindAll("Eye", head);
            rig.FindAll("Mouth", head);
            head.AddRange(antennae);

            rig.KeepRotation(rig.Find("ForelegL"));
            rig.KeepRotation(rig.Find("ForelegR"));
            var pivots = new List<int>();
            rig.FindAll("WingPivot", pivots);
            for (int i = 0; i < pivots.Count; i++) rig.KeepRotation(pivots[i]);

            // The legs' ends are measured once, while they still stand at rest; later only their places in the rig can change.
            for (int i = 0; i < legs.Count; i++)
            {
                Leg known = legs[i];
                known.Index = rig.Find(known.Name);
                known.LowerIndex = known.LowerName != null ? rig.Find(known.LowerName) : -1;
                legs[i] = known;
            }
            if (legs.Count > 0) return;
            for (int i = 0; i < CreatureJoints.LegCount; i++)
            {
                string whole = CreatureJoints.LegName(i);
                var leg = new Leg
                {
                    Name = whole + CreatureJoints.UpperSuffix,
                    LowerName = whole + CreatureJoints.LowerSuffix,
                    Row = CreatureJoints.RowOf(i),
                    IsLeft = CreatureJoints.IsLeft(i),
                };
                leg.Index = rig.Find(leg.Name);
                leg.LowerIndex = rig.Find(leg.LowerName);
                if (leg.Index >= 0 && leg.LowerIndex >= 0)
                {
                    leg.Joints = CreatureJoints.Leg(CreatureKind.Mantis, i);
                    leg.Hip = leg.Joints.Hip;
                    leg.Foot = leg.Joints.Foot;
                    legs.Add(leg);
                    continue;
                }
                leg.Name = whole;
                leg.LowerName = null;
                leg.Index = rig.Find(whole);
                leg.LowerIndex = -1;
                if (leg.Index >= 0 && TryMeasure(rig.PieceAt(leg.Index), out leg.Hip, out leg.Foot)) legs.Add(leg);
            }
        }

        /// <summary>For a leg in one piece without joints: its hip is the end by the body's middle and its foot the lowest point.</summary>
        private static bool TryMeasure(Transform leg, out Vector3 hip, out Vector3 foot)
        {
            hip = foot = Vector3.zero;
            if (!leg.TryGetComponent(out MeshFilter filter) || filter.sharedMesh == null || !filter.sharedMesh.isReadable) return false;
            Vector3[] vertices = filter.sharedMesh.vertices;
            if (vertices.Length == 0) return false;
            Matrix4x4 toModel = Matrix4x4.TRS(leg.localPosition, leg.localRotation, leg.localScale);
            for (int i = 0; i < vertices.Length; i++)
            {
                Vector3 point = toModel.MultiplyPoint3x4(vertices[i]);
                if (i == 0 || Mathf.Abs(point.x) < Mathf.Abs(hip.x)) hip = point;
                if (i == 0 || point.y < foot.y) foot = point;
            }
            return true;
        }

        private void LateUpdate()
        {
            // Every frame, even when the pose is skipped: a gap in the samples would read as a leap.
            motion.Sample(transform.position, transform.eulerAngles.y, Time.deltaTime);
            if (!lod.Tick(transform.position, Time.deltaTime, out float step)) return;
            if (rig.Refresh()) FindPieces();
            clock += step;

            bool grounded = TickLeap(step);
            TickBlends(grounded, step);
            bool isStill = pace < MovingPace || rocking > 0f;
            gaze.Tick(lod.IsNear, isStill ? StillHeadRate : MovingHeadRate, step);
            if (lod.IsNear) fidget.Tick(step);

            frame = model.localRotation;
            heading = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            headingToRoot = Quaternion.Inverse(transform.rotation) * heading;
            scale = Mathf.Max(0.01f, model.localScale.x);
            float stride = MantisStride.Length(pace, scale / MantisPlaceholderShape.Size);
            halfTravel = stride * GaitCycle.StanceShare * 0.5f;
            if (grounded) gait.Advance(pace * step, stride);

            rig.Begin();
            PoseBody();
            PoseHead();
            PoseAbdomen(step);
            ground.Step(grounded && lod.IsNear, transform.position, step);
            for (int i = 0; i < legs.Count; i++)
            {
                if (legs[i].HasKnee) PoseJointedLeg(i);
                else PoseLeg(legs[i]);
            }
            rig.Commit();

            float open = leap.Extend * presence;
            wings.Drive(new WingPose { FrequencyScale = 1f, AmplitudeScale = WingShiver, Raise = 22f * open, Sweep = -45f * open },
                rig.BodyRotation);
            float breath = Mathf.Sin(clock * BreathHertz * Mathf.PI * 2f);
            // Read by the tell next frame. Curled in, not cocked: cocked forelegs mean a strike.
            idle.Offer(rig.BodyRotation * Quaternion.Euler(breath * ForelegBreath + 30f * curl, 0f, 0f));
        }

        /// <summary>Steps the pounce. True while the feet are on the ground.</summary>
        private bool TickLeap(float step)
        {
            if (mantis == null) return true; // An NPC mantis never leaps.
            MantisController body = mantis.Controller;
            bool pouncing = body.IsPouncing;
            // The glide key is also the pounce key: held by a mantis whose wings cannot glide, it means nothing.
            flight.Tick(pouncing, mantis.HoldsGlide && body.Locomotion.CanGlide, body.Velocity.y, step);
            bool airborne = body.Simulates ? body.Locomotion.IsAirborne : flight.IsAirborne;
            leap.Tick(pouncing, airborne, step);
            return !airborne;
        }

        private void TickBlends(bool grounded, float step)
        {
            bool isDead = mantis != null && mantis.IsOwner && RunState.Instance != null && RunState.Instance.IsDead;
            // A new life stands up at once.
            curl = isDead ? Mathf.MoveTowards(curl, 1f, step / DeathSeconds) : 0f;

            bool atEase = idle.Weight > 0f || isDead;
            presence = Mathf.MoveTowards(presence, atEase ? 1f : 0f, step / (atEase ? ReturnSeconds : HushSeconds));

            pace = motion.GroundSpeed + Mathf.Abs(motion.TurnRate) * Mathf.Deg2Rad * TurnRadius;
            bool steps = grounded && !isDead && pace > MovingPace;
            stepping = Mathf.MoveTowards(stepping, steps ? 1f : 0f, step / StepBlendSeconds);

            bool stalks = mantis != null ? mantis.IsLow : pace > MovingPace && pace < CreepSpeed;
            rocking = Mathf.MoveTowards(rocking, stalks && grounded && !isDead ? 1f : 0f, step / BlendSeconds);
        }

        private void PoseBody()
        {
            float walk = gait.Phase * Mathf.PI * 2f;
            float rock = Mathf.Sin(clock * RockHertz * Mathf.PI * 2f) * rocking;
            float slump = Mathf.SmoothStep(0f, 1f, curl);

            var offset = new Vector3(rock * RockShift,
                Mathf.Sin(walk * 2f) * WalkBob * stepping - CrouchDrop * leap.Squash - 0.25f * slump, 0f);
            float roll = Mathf.Sin(walk) * WalkRoll * stepping + rock * RockRoll + 25f * slump;
            float squeeze = 1f - 0.1f * leap.Squash + 0.08f * leap.Extend;

            rig.BodyOffset = Quaternion.Inverse(frame) * offset * presence;
            rig.BodyRotation = ToModel(Quaternion.Euler(0f, 0f, roll * presence));
            rig.BodyStretch = new Vector3(1f, 1f, Mathf.Lerp(1f, squeeze, presence));
        }

        private void PoseHead()
        {
            if (headPiece < 0) return;
            for (int i = 0; i < antennae.Count; i++)
            {
                Vector3 root = rig.RestPosition(antennae[i]) + rig.RestRotation(antennae[i]) * AntennaRoot;
                rig.Turn(antennae[i], root, Quaternion.Euler(fidget.Flick(i) * presence, 0f, 0f));
            }

            float alive = presence * (1f - curl);
            Quaternion look = Quaternion.Euler(gaze.Pitch * alive, gaze.Yaw * alive, 0f)
                * Quaternion.Euler(0f, 0f, fidget.HeadTilt * alive);
            // The neck: the back of the head, a little below its middle.
            Vector3 neck = rig.RestPosition(headPiece) + new Vector3(0f, -0.03f, -0.08f);
            rig.Turn(head, neck, ToModel(look));
        }

        private void PoseAbdomen(float step)
        {
            float lag = Mathf.Clamp(-motion.TurnRate * AbdomenLagSeconds, -AbdomenMaxLag, AbdomenMaxLag);
            float breath = Mathf.Sin(clock * BreathHertz * Mathf.PI * 2f + 1f) * AbdomenBreath;
            float waist = 1f;
            float waistCurl = AbdomenCurl;
            if (tail != null)
            {
                tail.Follow(lag, 0f, JointFollowSeconds, step);
                tail.Pose(JointShare * presence, AbdomenBreath * JointShare * presence, clock * BreathHertz * Mathf.PI * 2f + 1f,
                    -JointCurl * curl * presence);
                waist = WaistShare;
                waistCurl = WaistCurl;
            }
            rig.Turn(abdomen, rig.RestPosition(abdomen),
                Quaternion.Euler((breath * waist - waistCurl * curl) * presence, lag * waist * presence, 0f));
        }

        /// <summary>
        /// Where a leg's foot belongs on the flat plane the body's root stands on, before it is lifted, and how high its step
        /// lifts it. Turned with the body, in metres from the root.
        /// </summary>
        private Vector3 Footfall(in Leg leg, out float lift)
        {
            Vector3 foot = restPosition + restRotation * (leg.Foot * scale);
            foot.y = 0f;
            lift = 0f;
            if (stepping <= 0f) return foot;
            float phase = gait.LegPhase(leg.Row, leg.IsLeft);
            // Each foot steps the way its own spot moves, which also covers backing up, sidestepping and turning.
            Vector3 travel = motion.LocalVelocity + Vector3.Cross(Vector3.up * (motion.TurnRate * Mathf.Deg2Rad), foot);
            travel.y = 0f;
            travel = Vector3.ClampMagnitude(travel / Mathf.Max(pace, MovingPace), 1.2f);
            lift = GaitCycle.Lift(phase) * StepLift * scale * stepping;
            return foot + travel * (GaitCycle.Reach(phase) * halfTravel * stepping);
        }

        /// <summary>Where a dead mantis draws a foot in to, in the model's space.</summary>
        private static Vector3 CurledFoot(in Leg leg, Vector3 hip) => hip + new Vector3(-0.4f * leg.Foot.x, -0.25f, 0.1f);

        /// <summary>
        /// Bends the leg at its knee so the foot stands on the ground under it, slopes included, whatever the body above does.
        /// It stays planted through a tell too: the body rears up over still feet.
        /// </summary>
        private void PoseJointedLeg(int index)
        {
            Leg leg = legs[index];
            Vector3 foot = Footfall(leg, out float lift);
            ground.Look(index, transform.position + heading * foot, scale);
            Vector3 up = Quaternion.Inverse(heading) * ground.Normal(index);
            foot += Vector3.up * ground.Height(index) + up * lift + new Vector3(0f, 0.12f, -0.4f) * (leap.Extend * scale);

            Vector3 hip = rig.BodyPoint(leg.Hip);
            Vector3 target = Quaternion.Inverse(frame) * (headingToRoot * foot - model.localPosition) / scale;
            target = Vector3.Lerp(target, CurledFoot(leg, hip), curl);
            Vector3 outward = Vector3.right * (leg.IsLeft ? -KneeSplay : KneeSplay);
            Vector3 bend = Quaternion.Inverse(frame) * (headingToRoot * (outward + up * (1f - curl)));
            leg.Joints.Reach(hip, target, bend, out Vector3 knee, out Quaternion upper, out Quaternion lower);
            rig.Place(leg.Index, hip, upper);
            rig.Place(leg.LowerIndex, knee, lower);
        }

        /// <summary>
        /// Swings the leg about its hip and lets it give in length, so its foot is where it should be: on the ground the
        /// body's root stands on, not where the leg happens to end in the pitched model. It stays put while the body above it rocks, crouches or lies low.
        /// </summary>
        private void PoseLeg(in Leg leg)
        {
            Vector3 foot = Footfall(leg, out float lift);
            foot += Vector3.up * lift + new Vector3(0f, 0.12f, -0.4f) * (leap.Extend * scale);

            Vector3 hip = rig.BodyPoint(leg.Hip);
            Vector3 target = Quaternion.Inverse(frame) * (foot - model.localPosition) / scale;
            target = Vector3.Lerp(target, CurledFoot(leg, hip), curl);

            Quaternion aim = Quaternion.FromToRotation(leg.Foot - leg.Hip, target - hip);
            aim = Quaternion.Slerp(Quaternion.identity, aim, presence);
            float length = (target - hip).magnitude / Mathf.Max(0.01f, (leg.Foot - leg.Hip).magnitude);
            rig.Grow(leg.Index, leg.Hip, Mathf.Lerp(1f, Mathf.Clamp(length, MinLegLength, MaxLegLength), presence));
            // The rig turns the leg with the body afterwards: take that out first, since the foot does not follow it.
            rig.Turn(leg.Index, leg.Hip, Quaternion.Inverse(rig.BodyRotation) * aim);
        }

        /// <summary>A turn about the body's own upright axes, as the pitched model's space sees it.</summary>
        private Quaternion ToModel(Quaternion turn) => Quaternion.Inverse(frame) * turn * frame;
    }
}
