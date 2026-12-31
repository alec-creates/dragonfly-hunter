using System.Collections.Generic;
using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// Moves a dragonfly's model to match what it is doing. Looks only: it poses the pieces inside the model and never the
    /// model or the root, so colliders, the networked bank and the camera stay where they were. The same component runs on
    /// the local player, on another player's puppet and on an NPC. What a puppet or NPC is doing is read from its motion,
    /// its synced perch and the flies that vanish in its legs. Focus is the exception: nobody else is told about it, so it
    /// only shows on its owner's screen. Add with <see cref="Ensure"/>.
    /// </summary>
    [DefaultExecutionOrder(50)]
    public sealed class DragonflyAnimator : MonoBehaviour
    {
        // Above any cruise, below a dash (26 m/s) and an intercept (34 m/s).
        private const float PlayerDashSpeed = 15f;
        // NPCs never dash; their burst is a chase or an escape near their top speed of 8 to 10 m/s.
        private const float NpcDashSpeed = 7.5f;
        private const float DashEndShare = 0.8f;

        private const float NpcBank = 40f;
        private const float NpcPitch = 30f;
        private const float LeanSharpness = 8f;

        private const float AimYaw = 40f;
        private const float AimPitch = 30f;
        private const float AimSharpness = 12f;
        /// <summary>Share of the turn toward a target the body makes; the head adds the rest.</summary>
        private const float BodyAimShare = 0.3f;

        // Other machines see a dragonfly and the fly it takes a little apart, more so at speed.
        private const float BasketAhead = 0.7f;
        private const float SnatchRange = 2.5f;
        private const float SnatchSecondsOfLag = 0.08f;

        private const float ChewsPerSecond = 5f;
        private const float TwitchSeconds = 0.22f;
        private const float HoverSpeed = 3f;
        private const float TailFollowSeconds = 0.14f;
        private const float DeathSink = 0.2f;

        // Where the head meets the thorax, the abdomen's front end, and the middle of the walking legs, in the model's space.
        private static readonly Vector3 Neck = new Vector3(0f, 0.02f, 0.27f);
        private static readonly Vector3 Waist = new Vector3(0f, 0f, -0.22f);
        private static readonly Vector3 Hips = new Vector3(0f, -0.06f, 0.02f);

        // Beats stay under half of 60 frames a second, or the blur would seem to run backwards.
        private static readonly WingPose FocusWings = new WingPose { FrequencyScale = 1.4f, AmplitudeScale = 0.6f, Raise = 4f, Sweep = 8f };
        private static readonly WingPose DashWings = new WingPose { FrequencyScale = 1.4f, AmplitudeScale = 0.35f, Raise = 6f, Sweep = 48f };
        private static readonly WingPose FlareWings = new WingPose { FrequencyScale = 1.1f, AmplitudeScale = 0.6f, Raise = 36f, Sweep = 28f };
        private static readonly WingPose TakeOffWings = new WingPose { FrequencyScale = 1.5f, AmplitudeScale = 1.6f, Raise = 8f, Sweep = 0f };
        private static readonly WingPose RestWings = new WingPose { FrequencyScale = 0.75f, AmplitudeScale = 0f, Raise = -10f, Sweep = 32f };
        private static readonly WingPose DeadWings = new WingPose { FrequencyScale = 0.75f, AmplitudeScale = 0f, Raise = 14f, Sweep = 72f };

        private readonly BodyMotion motion = new BodyMotion();
        private readonly AnimationLod lod = new AnimationLod();
        private readonly DragonflyVerbs verbs = new DragonflyVerbs();
        private readonly List<int> head = new List<int>();
        private readonly List<int> wings = new List<int>();

        private DragonflyController controller;
        private InterceptAssist assist;
        private NetworkDragonfly network;
        private Transform model;
        private CreatureRig rig;
        private WingFlap flap;
        private int abdomen, legs, forelegL, forelegR, mouth;

        private float clock;
        private bool fastEnough;
        private float bank, pitch;
        private float aimYaw, aimPitch;
        private float tailYaw, tailYawSpeed, tailPitch, tailPitchSpeed;
        private float twitchIn;
        private float twitchAge = TwitchSeconds;
        private float twitchSide = 1f;

        // Only the machine that flies this body keeps its controller switched on.
        private bool IsFlownHere => controller != null && controller.IsFlownHere;
        private bool IsPerched => IsFlownHere ? controller.IsPerched : network != null && network.IsSpawned && network.IsPerched;
        private bool IsDead => IsFlownHere && RunState.Instance != null && RunState.Instance.IsDead;

        public static DragonflyAnimator Ensure(GameObject body)
        {
            if (body == null) return null;
            return body.TryGetComponent(out DragonflyAnimator found) ? found : body.AddComponent<DragonflyAnimator>();
        }

        /// <summary>A new life in the same body: nothing of the last one carries over.</summary>
        public void ResetForNewLife()
        {
            verbs.Reset();
            motion.Restart();
            fastEnough = false;
            bank = pitch = aimYaw = aimPitch = 0f;
            tailYaw = tailYawSpeed = tailPitch = tailPitchSpeed = 0f;
            twitchAge = TwitchSeconds;
        }

        private void Awake()
        {
            controller = GetComponent<DragonflyController>();
            assist = GetComponent<InterceptAssist>();
            network = GetComponent<NetworkDragonfly>();
            model = transform.Find("Model");
            if (model == null)
            {
                enabled = false;
                return;
            }
            rig = new CreatureRig(model);
            flap = WingFlap.Ensure(model);
            FindPieces();
            // So a swarm does not bob in step.
            clock = Random.Range(0f, 60f);
        }

        private void OnEnable()
        {
            DragonflyCatcher.AnyCaught += OnPreyCaught;
            FlyPrey.Vanished += OnPreyVanished;
        }

        private void OnDisable()
        {
            DragonflyCatcher.AnyCaught -= OnPreyCaught;
            FlyPrey.Vanished -= OnPreyVanished;
            ResetForNewLife();
            Rest();
        }

        /// <summary>Puts every piece back as it was built until the next frame, for whoever measures or adds to the model.</summary>
        public void Rest() => rig?.Rest();

        private void OnPreyCaught(Transform catcher, Vector3 where)
        {
            if (catcher == transform) verbs.Catch();
        }

        private void OnPreyVanished(Vector3 where)
        {
            if (IsFlownHere) return;
            Vector3 basket = transform.position + transform.forward * BasketAhead;
            float range = SnatchRange + motion.Speed * SnatchSecondsOfLag;
            if ((where - basket).sqrMagnitude <= range * range) verbs.Catch();
        }

        private void FindPieces()
        {
            head.Clear();
            AddToHead("Head");
            AddToHead("EyeL");
            AddToHead("EyeR");
            mouth = AddToHead("Mouth");
            // A dressed body carries its abdomen in a socket; an undressed one has only the prefab's own.
            abdomen = rig.Find("AbdomenTip");
            if (abdomen < 0) abdomen = rig.Find("Abdomen");
            legs = rig.Find("Legs");
            forelegL = rig.Find("ForelegL");
            forelegR = rig.Find("ForelegR");
            wings.Clear();
            rig.FindAll("WingPivot", wings);
            for (int i = 0; i < wings.Count; i++) rig.KeepRotation(wings[i]);
        }

        private int AddToHead(string pieceName)
        {
            int index = rig.Find(pieceName);
            if (index >= 0) head.Add(index);
            return index;
        }

        private void LateUpdate()
        {
            // Every frame, even when the pose is skipped: a gap in the samples would read as a dash.
            motion.Sample(transform.position, transform.eulerAngles.y, Time.deltaTime);
            if (!lod.Tick(transform.position, Time.deltaTime, out float step)) return;
            if (rig.Refresh()) FindPieces();

            clock += step;
            verbs.Step(IsFlownHere && controller.IsFocusing, IsDashing(), IsPerched, IsDead, motion.Speed, step);
            FollowAim(step);
            FollowTail(step);
            float twitch = Twitch(step);

            rig.Begin();
            float roll = PoseBody(step);
            PoseHead(roll, twitch);
            PoseAbdomen();
            PoseLegs();
            rig.Commit();
            flap.Drive(PoseWings(twitch), rig.BodyRotation);
        }

        private bool IsDashing()
        {
            if (IsFlownHere) return controller.IsIntercepting || controller.IsDarting;
            float start = controller != null ? PlayerDashSpeed : NpcDashSpeed;
            fastEnough = motion.Speed > (fastEnough ? start * DashEndShare : start);
            return fastEnough;
        }

        /// <summary>Eases the gaze toward the focused prey's meeting point, or along the line of an intercept.</summary>
        private void FollowAim(float step)
        {
            float yaw = 0f, up = 0f;
            if (TryGetAim(out Vector3 direction))
            {
                Vector3 local = model.InverseTransformDirection(direction);
                yaw = Mathf.Clamp(Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg, -AimYaw, AimYaw);
                up = Mathf.Clamp(Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg, -AimPitch, AimPitch);
            }
            float ease = 1f - Mathf.Exp(-AimSharpness * step);
            aimYaw = Mathf.Lerp(aimYaw, yaw, ease);
            aimPitch = Mathf.Lerp(aimPitch, -up, ease);
        }

        private bool TryGetAim(out Vector3 direction)
        {
            direction = default;
            if (!IsFlownHere || IsDead) return false;
            if (controller.IsIntercepting)
            {
                direction = controller.StrikeDirection;
                return true;
            }
            if (!controller.IsFocusing || assist == null || !assist.TryGetFocusPoint(out Vector3 point)) return false;
            direction = point - model.position;
            return direction.sqrMagnitude > 0.01f;
        }

        /// <summary>The abdomen trails behind the body's turns and climbs, and catches up without swinging past.</summary>
        private void FollowTail(float step)
        {
            float yaw = Mathf.Clamp(-motion.TurnRate * 0.06f, -14f, 14f);
            float drop = Mathf.Clamp(-motion.Climb * 1.6f, -10f, 10f);
            tailYaw = Mathf.SmoothDamp(tailYaw, yaw, ref tailYawSpeed, TailFollowSeconds, Mathf.Infinity, step);
            tailPitch = Mathf.SmoothDamp(tailPitch, drop, ref tailPitchSpeed, TailFollowSeconds, Mathf.Infinity, step);
        }

        /// <summary>0 to 1 and back: a wing flick and a glance, now and then while it sits.</summary>
        private float Twitch(float step)
        {
            twitchAge += step;
            if (verbs.Rest >= 1f && lod.IsNear)
            {
                twitchIn -= step;
                if (twitchIn <= 0f)
                {
                    twitchIn = Random.Range(1.5f, 5f);
                    twitchAge = 0f;
                    twitchSide = -twitchSide;
                }
            }
            return twitchAge < TwitchSeconds ? Mathf.Sin(twitchAge / TwitchSeconds * Mathf.PI) : 0f;
        }

        /// <summary>Returns the roll it gave the body.</summary>
        private float PoseBody(float step)
        {
            // The flight controller already banks and pitches a player's model, and that reaches puppets. An NPC only yaws.
            if (controller == null)
            {
                float ease = 1f - Mathf.Exp(-LeanSharpness * step);
                bank = Mathf.Lerp(bank, BodyLean.Bank(motion.TurnRate, NpcBank), ease);
                pitch = Mathf.Lerp(pitch, BodyLean.Pitch(motion.Speed, motion.Climb, NpcPitch), ease);
            }

            float hover = (1f - Mathf.Clamp01(motion.Speed / HoverSpeed)) * (1f - verbs.Rest) * (1f - verbs.Death);
            float roll = bank + hover * 1.2f * Mathf.Sin(clock * 3.1f) + verbs.Death * 100f;
            float nose = pitch + aimPitch * BodyAimShare - 16f * verbs.Flare - 10f * verbs.TakeOff;
            rig.BodyRotation = Quaternion.Euler(nose, aimYaw * BodyAimShare, roll);

            Vector3 offset = new Vector3(0.008f * Mathf.Sin(clock * 1.7f), 0.014f * Mathf.Sin(clock * 2.6f), 0f) * hover;
            // Down in the world, whichever way the model is turned.
            offset += model.InverseTransformDirection(Vector3.down) * (DeathSink * verbs.Death);
            offset.y += 0.03f * verbs.TakeOff - 0.02f * verbs.Rest;
            rig.BodyOffset = offset;

            // The pieces barely overlap: more stretch than this would open a gap at the neck.
            float length = 0.07f * verbs.Dash - 0.12f * verbs.Squash;
            rig.BodyStretch = new Vector3(1f - length * 0.5f, 1f - length * 0.5f, 1f + length);
            return roll;
        }

        private void PoseHead(float bodyRoll, float twitch)
        {
            float alive = 1f - verbs.Death;
            // Real dragonflies keep their eyes level while the body banks, and look into a turn.
            float level = Mathf.Clamp(-0.35f * (Mathf.DeltaAngle(0f, model.localEulerAngles.z) + bodyRoll), -16f, 16f) * alive;
            float lead = Mathf.Clamp(motion.TurnRate * 0.05f, -10f, 10f) * alive * (1f - verbs.Focus);
            float bite = lod.IsNear ? verbs.Chew * Mathf.Sin(clock * ChewsPerSecond * 2f * Mathf.PI) : 0f;

            float nod = aimPitch * (1f - BodyAimShare) + 20f * verbs.Grab + 7f * verbs.Chew + 3.5f * bite + 25f * verbs.Death;
            float turn = aimYaw * (1f - BodyAimShare) + lead + 9f * twitch * twitchSide;
            rig.Turn(head, Neck, Quaternion.Euler(nod, turn, level));
            // Forward onto the prey, and no further than the neck reaches.
            Vector3 jab = new Vector3(0f, -0.008f, 0.02f) * (verbs.Grab * (1f - verbs.Dash));
            for (int i = 0; i < head.Count; i++) rig.Move(head[i], jab);
            rig.Move(mouth, new Vector3(0f, 0.008f * bite, 0f));
        }

        private void PoseAbdomen()
        {
            // Drawn out straight behind a dash.
            float loose = (1f - verbs.Dash) * (1f - verbs.Death);
            float breath = 1.2f * Mathf.Sin(clock * 2.1f);
            float lift = (tailPitch + breath) * loose + 6f * verbs.Rest - 12f * verbs.Flare - 45f * verbs.Death;
            rig.Turn(abdomen, Waist, Quaternion.Euler(lift, tailYaw * loose, 0f));
        }

        private void PoseLegs()
        {
            // Negative swings the feet forward, positive tucks them back.
            float walking = -32f * verbs.Grab - 16f * verbs.Carry + 25f * verbs.Dash - 18f * verbs.Flare + 20f * verbs.TakeOff + 35f * verbs.Death;
            rig.Turn(legs, Hips, Quaternion.Euler(walking, 0f, 0f));
            rig.Move(legs, new Vector3(0f, -0.04f * verbs.Flare - 0.01f * verbs.Rest + 0.03f * verbs.Death, 0f));

            float catching = -35f * verbs.Grab - 12f * verbs.Carry + 30f * verbs.Dash + 35f * verbs.Flare + 40f * verbs.Rest + 60f * verbs.Death;
            // The two catching legs close on each other around the prey.
            float close = 6f * verbs.Grab + 16f * verbs.Carry + 30f * verbs.Death;
            rig.Turn(forelegL, rig.RestPosition(forelegL), Quaternion.Euler(catching, 0f, close));
            rig.Turn(forelegR, rig.RestPosition(forelegR), Quaternion.Euler(catching, 0f, -close));
        }

        /// <summary>Later acts cover earlier ones: a dash breaks a focus, a perch ends a flight, death ends everything.</summary>
        private WingPose PoseWings(float twitch)
        {
            WingPose pose = WingPose.Flying;
            pose.FrequencyScale = WingBeat.FrequencyScale(motion.Speed, motion.Climb);
            pose.AmplitudeScale = WingBeat.AmplitudeScale(motion.Speed, motion.Climb);
            pose = WingPose.Lerp(pose, FocusWings, verbs.Focus);
            pose = WingPose.Lerp(pose, RestWings, verbs.Rest);
            pose = WingPose.Lerp(pose, FlareWings, verbs.Flare);
            pose = WingPose.Lerp(pose, TakeOffWings, verbs.TakeOff);
            pose = WingPose.Lerp(pose, DashWings, verbs.Dash);
            pose = WingPose.Lerp(pose, DeadWings, verbs.Death);
            pose.Raise += 14f * twitch * (1f - verbs.Death);
            return pose;
        }
    }
}
