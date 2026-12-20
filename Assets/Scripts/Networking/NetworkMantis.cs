using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.UI;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Network glue for the player mantis, the walking counterpart of <see cref="NetworkMoth"/>. Host-authoritative: the
    /// host's <see cref="MantisController"/> moves the body (the prefab's NetworkTransform is server-authoritative) from the
    /// intent the owner sends (stick, facing, glide and sprint held, and each pounce as an RPC), which the host sanitizes first. The
    /// owner keeps the camera's look locally and sees its body follow the host. Every other machine just shows the pose. The grab and camouflage live on
    /// <see cref="MantisGrabber"/>, bites and vitals on <see cref="PlayerCombat"/>. Listed in <see cref="MarshBugs"/> on
    /// the host and wears the owner's parts build that the host checked and replicated, like the flyers. Others see it
    /// through <see cref="MarshSight"/> with the host's camouflage (stillness and parts) from the grabber.
    /// </summary>
    [RequireComponent(typeof(MantisController))]
    public class NetworkMantis : NetworkBehaviour, IMarshBug, IPartBuildCarrier, ISightFactors
    {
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
        private readonly NetworkVariable<int> sharedLineage = new NetworkVariable<int>(0);
        private readonly NetworkVariable<FixedString512Bytes> sharedBuild = new NetworkVariable<FixedString512Bytes>();
        // The owner's worn Creature Editor blueprint (BlueprintPayload, checked by the host); empty = the default model.
        private readonly NetworkVariable<FixedString4096Bytes> sharedBlueprint = new NetworkVariable<FixedString4096Bytes>();
        private WornBuild worn;

        private MantisController controller;
        private MantisGrabber grabber;

        public Transform Body => transform;
        public SpeciesId Species => SpeciesId.PrayingMantis;
        public bool IsPlayerControlled => true;
        public int LineageId => PlayerLineage.Resolve(sharedLineage.Value, this);
        public bool IsHuntable => IsOwner ? LocalHuntable : sharedHuntable.Value;
        public Vector3 Velocity => controller.Velocity;
        public bool StunsPredators => IsOwner ? LocalStun : sharedStun.Value;
        public PartBuild Build => worn.Build(SpeciesId.PrayingMantis);
        public MantisController Controller => controller;
        public MantisGrabber Grabber => grabber;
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

        /// <summary>Host only, before spawning: the owner's parts build, already checked by the host.</summary>
        public void SetBuild(string ids) => sharedBuild.Value = new FixedString512Bytes(ids ?? "");

        /// <summary>Host only, before spawning: the owner's blueprint payload, already validated by the host (empty for the default model).</summary>
        public void SetBlueprint(string payload) => sharedBlueprint.Value = new FixedString4096Bytes(payload ?? "");

        private void Awake()
        {
            controller = GetComponent<MantisController>();
            grabber = GetComponent<MantisGrabber>();
            worn = new WornBuild(gameObject);
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) MarshBugs.Register(this);
            controller.Configure(IsServer, IsOwner);
            sharedBuild.OnValueChanged += OnBuildChanged;
            sharedBlueprint.OnValueChanged += OnBlueprintChanged;
            ShowBlueprint();
            ShowBuild();
            if (IsOwner)
            {
                worn.TellOwnerAboutSwaps(sharedBuild.Value.ToString());
                ChaseCamera chase = FindAnyObjectByType<ChaseCamera>(FindObjectsInactive.Include);
                if (chase != null) chase.SetTarget(controller);
            }
            if (!IsServer)
            {
                // Only the host's physics moves a mantis: copies elsewhere never bump anyone.
                Collider[] colliders = GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = false;
            }
            if (IsOwner) return;
            sharedHuntable.OnValueChanged += OnHuntableChanged;
            SetVisible(sharedHuntable.Value);
        }

        public override void OnNetworkDespawn()
        {
            MarshBugs.Unregister(this);
            sharedHuntable.OnValueChanged -= OnHuntableChanged;
            sharedBuild.OnValueChanged -= OnBuildChanged;
            sharedBlueprint.OnValueChanged -= OnBlueprintChanged;
        }

        private void OnHuntableChanged(bool previous, bool current) => SetVisible(current);

        private void OnBuildChanged(FixedString512Bytes previous, FixedString512Bytes current) => ShowBuild();

        private void OnBlueprintChanged(FixedString4096Bytes previous, FixedString4096Bytes current) => ShowBlueprint();

        private void ShowBlueprint() => WornBlueprintLook.Ensure(gameObject).Show(sharedBlueprint.Value.ToString(), SpeciesId.PrayingMantis);

        private void ShowBuild()
        {
            worn.Show(SpeciesId.PrayingMantis, sharedBuild.Value.ToString());
            controller.SetBuild(Build);
            if (grabber != null) grabber.SetBuild(Build);
            if (!IsOwner) SetVisible(sharedHuntable.Value);
        }

        private void SetVisible(bool visible)
        {
            // Read again each time: the parts build adds renderers after Awake. Only on a state change.
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = visible;
        }

        private void Update()
        {
            if (!IsSpawned) return;
            if (IsOwner) OwnerTick();
            else if (IsServer) controller.Drive(new MantisIntent(sharedMove.Value, sharedYaw.Value, false, sharedGlide.Value, sharedSprint.Value));
        }

        private void OwnerTick()
        {
            bool huntable = LocalHuntable;
            if (sharedHuntable.Value != huntable) sharedHuntable.Value = huntable;
            bool stun = LocalStun;
            if (sharedStun.Value != stun) sharedStun.Value = stun;
            // The host's own mantis reads its input straight into its controller.
            if (IsServer) return;

            MantisIntent intent = controller.LocalIntent;
            if ((intent.Move - sharedMove.Value).sqrMagnitude > moveSendThreshold * moveSendThreshold
                || (intent.Move.sqrMagnitude == 0f && sharedMove.Value.sqrMagnitude > 0f))
                sharedMove.Value = intent.Move;
            if (Mathf.Abs(Mathf.DeltaAngle(sharedYaw.Value, intent.Yaw)) > yawSendThreshold) sharedYaw.Value = intent.Yaw;
            if (sharedGlide.Value != intent.GlideHeld) sharedGlide.Value = intent.GlideHeld;
            if (sharedSprint.Value != intent.SprintHeld) sharedSprint.Value = intent.SprintHeld;
            if (intent.HopPressed) HopRpc(intent.Yaw);
        }

        /// <summary>The owner pressed pounce. The facing rides along so the pounce goes where the owner was looking.</summary>
        [Rpc(SendTo.Server)]
        private void HopRpc(float yaw, RpcParams rpcParams = default)
        {
            if (rpcParams.Receive.SenderClientId != OwnerClientId) return;
            controller.Drive(new MantisIntent(sharedMove.Value, yaw, true, sharedGlide.Value, sharedSprint.Value));
        }

        public override void OnDestroy()
        {
            MarshBugs.Unregister(this);
            base.OnDestroy();
        }
    }
}
