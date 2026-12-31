using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Network glue for the player mantis, the walking counterpart of <see cref="NetworkMoth"/>. Host-authoritative: the
    /// host's <see cref="MantisController"/> moves the body (the prefab's NetworkTransform is server-authoritative) from the
    /// intent the owner sends (stick, facing, glide, sprint and stalk held, and each pounce as an RPC), which the host sanitizes first. The
    /// owner keeps the camera's look locally and sees its body follow the host. Every other machine just shows the pose. The grab and camouflage live on
    /// <see cref="MantisGrabber"/>, bites and vitals on <see cref="PlayerCombat"/>. Listed in <see cref="MarshBugs"/> on
    /// the host. In the Arena it carries the build the host's match gave it, like the flyers. Others see it
    /// through <see cref="MarshSight"/> with the host's camouflage (stillness and parts) from the grabber.
    /// </summary>
    [RequireComponent(typeof(MantisController))]
    public class NetworkMantis : NetworkBehaviour, IMarshBug, ISightFactors
    {
        private const float UnfurlSeconds = 0.9f;

        [Tooltip("Stick change before the owner sends a new one to the host.")]
        [SerializeField] private float moveSendThreshold = 0.05f;
        [Tooltip("Degrees of turn before the owner sends a new facing to the host.")]
        [SerializeField] private float yawSendThreshold = 1f;

        private readonly NetworkVariable<bool> sharedHuntable =
            new NetworkVariable<bool>(true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<bool> sharedStun =
            new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<Vector2> sharedMove =
            new NetworkVariable<Vector2>(Vector2.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<float> sharedYaw =
            new NetworkVariable<float>(0f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<bool> sharedGlide =
            new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<bool> sharedSprint =
            new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<bool> sharedStalk =
            new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        // How the owner's adult looks (SharedLook): its growth stage and its morph. Cosmetic, and the owner may send anything:
        // only the puppet's model reads them, never a rule.
        private readonly NetworkVariable<byte> sharedStage =
            new NetworkVariable<byte>(SharedLook.NotSent, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<byte> sharedMorph =
            new NetworkVariable<byte>(SharedLook.DefaultMorph, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly SharedStageWait stageWait = new SharedStageWait();
        private readonly NetworkVariable<int> sharedLineage = new NetworkVariable<int>(0);
        // Part ids of an Arena build (ArenaBuildSync); empty in the marsh, where every bug has its species' default parts.
        private readonly NetworkVariable<FixedString512Bytes> sharedArenaBuild = new NetworkVariable<FixedString512Bytes>();
        private PartBuild build;

        private MantisController controller;
        private MantisGrabber grabber;
        private PlayerCombat combat;
        private MantisAnimator animator;
        private bool wasShown;

        public Transform Body => transform;
        public SpeciesId Species => SpeciesId.PrayingMantis;
        public bool IsPlayerControlled => true;
        public int LineageId => PlayerLineage.Resolve(sharedLineage.Value, this);
        public bool IsHuntable => IsOwner ? LocalHuntable : sharedHuntable.Value;
        public Vector3 Velocity => controller.Velocity;
        public bool StunsPredators => IsOwner ? LocalStun : sharedStun.Value;
        public PartBuild Build => build ??= ArenaBuildSync.Resolve(SpeciesId.PrayingMantis, sharedArenaBuild.Value.ToString());
        public MantisController Controller => controller;
        public MantisGrabber Grabber => grabber;
        /// <summary>The stalk key is held: the body goes low, on every machine.</summary>
        public bool IsLow => IsOwner ? controller.LocalIntent.StalkHeld : sharedStalk.Value;
        /// <summary>The glide key is held, on every machine.</summary>
        public bool HoldsGlide => IsOwner ? controller.LocalIntent.GlideHeld : sharedGlide.Value;
        public VisibilityFactors SightFactors => grabber != null ? grabber.SightFactors : VisibilityFactors.Open;

        private static bool LocalHuntable
        {
            get
            {
                RunState run = RunState.Instance;
                if (run != null && run.IsDead) return false;
                if (GameSession.Exists && !GameSession.Instance.InArena && GameSession.Instance.GenerationComplete) return false;
                if (GameSession.Exists && GameSession.Instance.IsTransitioning) return false;
                return !GameSession.GameplayPaused;
            }
        }

        private static bool LocalStun => RunState.Instance != null && RunState.Instance.PredatorsStunned;

        /// <summary>Host only, before spawning: the owner's save lineage id.</summary>
        public void SetLineage(int lineage) => sharedLineage.Value = lineage > 0 ? lineage : 0;

        /// <summary>Host only, before spawning into the Arena: the build its match gave this player, as part ids.</summary>
        public void SetArenaBuild(string ids) => sharedArenaBuild.Value = new FixedString512Bytes(ids ?? "");

        private void Awake()
        {
            controller = GetComponent<MantisController>();
            grabber = GetComponent<MantisGrabber>();
            combat = GetComponent<PlayerCombat>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) MarshBugs.Register(this);
            controller.Configure(IsServer, IsOwner);
            SpeciesLook.Ensure(gameObject).Dress(SpeciesId.PrayingMantis);
            animator = MantisAnimator.Ensure(gameObject, MantisTell.Ensure(gameObject).Idle);
            controller.SetBuild(Build);
            if (grabber != null) grabber.SetBuild(Build);
            if (IsOwner)
            {
                ChaseCamera chase = FindAnyObjectByType<ChaseCamera>(FindObjectsInactive.Include);
                if (chase != null) chase.SetTarget(controller);
                // Before the first send, so a host's bug arrives everywhere already in its size and colours.
                ShareLook();
            }
            if (!IsServer)
            {
                // Only the host's physics moves a mantis: copies elsewhere never bump anyone.
                Collider[] colliders = GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = false;
            }
            if (IsOwner) return;
            sharedHuntable.OnValueChanged += OnHuntableChanged;
            sharedStage.OnValueChanged += OnSharedLookChanged;
            sharedMorph.OnValueChanged += OnSharedLookChanged;
            // Everyone looks alike in the Arena: nothing to wait for.
            if (GameSession.Exists && GameSession.Instance.InArena) stageWait.Skip();
            ShowSharedLook();
            ShowPuppet();
        }

        /// <summary>This machine just joined: the mantises already here molted long ago, so their wings are open.</summary>
        protected override void OnNetworkSessionSynchronized()
        {
            wasShown = true;
            if (animator != null) animator.Unfurl(0f);
            base.OnNetworkSessionSynchronized();
        }

        public override void OnNetworkDespawn()
        {
            MarshBugs.Unregister(this);
            sharedHuntable.OnValueChanged -= OnHuntableChanged;
            sharedStage.OnValueChanged -= OnSharedLookChanged;
            sharedMorph.OnValueChanged -= OnSharedLookChanged;
        }

        private void OnHuntableChanged(bool previous, bool current)
        {
            // Out of play also means laying eggs, a menu or a molt: only a body without vitality leaves a corpse.
            bool died = combat != null && combat.MaxVitality > 0f && combat.Vitality <= 0f;
            if (previous && !current && died && !stageWait.IsWaiting) BugCorpse.Drop(transform.Find("Model"), Velocity);
            ShowPuppet();
        }

        private void ShowPuppet()
        {
            bool visible = sharedHuntable.Value && !stageWait.IsWaiting;
            SetVisible(visible);
            if (!visible || wasShown) return;
            // Its first sight of the marsh, not every return from a menu.
            wasShown = true;
            if (animator != null) animator.Unfurl(UnfurlSeconds);
        }

        private void SetVisible(bool visible)
        {
            // Read again each time: the species look adds renderers after Awake. Only on a state change.
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = visible;
        }

        private void Update()
        {
            if (!IsSpawned) return;
            if (IsOwner)
            {
                OwnerTick();
                return;
            }
            WaitForLook();
            if (IsServer) controller.Drive(new MantisIntent(sharedMove.Value, sharedYaw.Value, false, sharedGlide.Value, sharedSprint.Value, sharedStalk.Value));
        }

        private void OwnerTick()
        {
            bool huntable = LocalHuntable;
            if (sharedHuntable.Value != huntable) sharedHuntable.Value = huntable;
            bool stun = LocalStun;
            if (sharedStun.Value != stun) sharedStun.Value = stun;
            bool stalk = controller.LocalIntent.StalkHeld;
            if (sharedStalk.Value != stalk) sharedStalk.Value = stalk;
            ShareLook();
            // The host's own mantis reads its input straight into its controller.
            if (IsServer) return;

            MantisIntent intent = controller.LocalIntent;
            if ((intent.Move - sharedMove.Value).sqrMagnitude > moveSendThreshold * moveSendThreshold
                || (intent.Move.sqrMagnitude == 0f && sharedMove.Value.sqrMagnitude > 0f))
                sharedMove.Value = intent.Move;
            if (Mathf.Abs(Mathf.DeltaAngle(sharedYaw.Value, intent.Yaw)) > yawSendThreshold) sharedYaw.Value = intent.Yaw;
            if (sharedGlide.Value != intent.GlideHeld) sharedGlide.Value = intent.GlideHeld;
            if (sharedSprint.Value != intent.SprintHeld) sharedSprint.Value = intent.SprintHeld;
            if (intent.HopPressed) HopRpc(intent.Yaw, grabber != null && grabber.Phase == MantisGrabPhase.Holding);
        }

        /// <summary>Owner: tells the others how grown this adult is and what it wears. Repeats cost nothing.</summary>
        private void ShareLook()
        {
            byte stage = LifeGrowth.LocalStageCode;
            if (sharedStage.Value != stage) sharedStage.Value = stage;
            byte morph = MorphLook.LocalMorphCode(Species);
            if (sharedMorph.Value != morph) sharedMorph.Value = morph;
        }

        private void OnSharedLookChanged(byte previous, byte current) => ShowSharedLook();

        /// <summary>Puppet: size, colours and the body itself appear together, once the owner's stage is known or overdue.</summary>
        private void ShowSharedLook()
        {
            bool wasWaiting = stageWait.IsWaiting;
            stageWait.Hear(sharedStage.Value);
            if (stageWait.IsWaiting) return;
            ApplySharedLook();
            if (wasWaiting) ShowPuppet();
        }

        private void ApplySharedLook()
        {
            LifeGrowth.Ensure(gameObject).ShowShared(stageWait.Stage);
            MorphLook.Ensure(gameObject).ShowShared(SharedLook.DecodeMorph(sharedMorph.Value, Species));
        }

        private void WaitForLook()
        {
            if (!stageWait.IsWaiting) return;
            stageWait.Tick(Time.unscaledDeltaTime);
            if (stageWait.IsWaiting) return;
            ApplySharedLook();
            ShowPuppet();
        }

        /// <summary>
        /// The owner pressed pounce. The facing rides along so the pounce goes where the owner was looking.
        /// <paramref name="letGo"/>: its screen already showed a hold, as with the grab key (<see cref="MantisGrabber"/>).
        /// </summary>
        [Rpc(SendTo.Server)]
        private void HopRpc(float yaw, bool letGo, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            controller.Drive(new MantisIntent(sharedMove.Value, yaw, true, sharedGlide.Value, sharedSprint.Value, sharedStalk.Value), letGo);
        }

        public override void OnDestroy()
        {
            MarshBugs.Unregister(this);
            base.OnDestroy();
        }
    }
}
