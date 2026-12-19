using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.UI;
using Unity.Collections;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Network glue for the player moth prefab, the moth's counterpart of <see cref="NetworkDragonfly"/>. The
    /// owner flies it (its <see cref="MothController"/> starts disabled and is switched on for the owner only, and
    /// takes the chase camera); every other copy is a puppet moved by the owner-authoritative NetworkTransform.
    /// Hunting it is combat: a dragonfly bites it through <see cref="PlayerCombat"/> on the host, where the moth's
    /// flee and flutter dodge count, and the moth's owner dies only when the host says it was eaten. The moth fights
    /// back the same way: a weak, short bite, one dash, and Dust Burst, in the marsh and in the Arena.
    /// On the host it is listed in <see cref="MarshBugs"/>, so NPC dragonflies hunt it like any player.
    /// Like the dragonfly, it wears the owner's parts build that the host checked and replicated.
    /// </summary>
    [RequireComponent(typeof(MothController))]
    public class NetworkMoth : NetworkBehaviour, IMarshBug, IPartBuildCarrier
    {
        [Tooltip("Velocity change, in m/s, before the owner sends a new velocity to the host.")]
        [SerializeField] private float velocitySendThreshold = 0.25f;

        private readonly NetworkVariable<bool> sharedHuntable =
            new NetworkVariable<bool>(true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<Vector3> sharedVelocity =
            new NetworkVariable<Vector3>(Vector3.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<int> sharedLineage = new NetworkVariable<int>(0);
        private readonly NetworkVariable<bool> sharedStun =
            new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<FixedString512Bytes> sharedBuild = new NetworkVariable<FixedString512Bytes>();
        // The owner's worn Creature Editor blueprint (BlueprintPayload, checked by the host); empty = the default model.
        private readonly NetworkVariable<FixedString4096Bytes> sharedBlueprint = new NetworkVariable<FixedString4096Bytes>();
        private WornBuild worn;

        private MothController controller;
        private Rigidbody body;

        public Transform Body => transform;
        public SpeciesId Species => SpeciesId.Moth;
        public bool IsPlayerControlled => true;
        public int LineageId => PlayerLineage.Resolve(sharedLineage.Value, this);
        public bool IsHuntable => IsOwner ? LocalHuntable : sharedHuntable.Value;
        public Vector3 Velocity => IsOwner ? controller.Velocity : sharedVelocity.Value;
        public bool StunsPredators => IsOwner ? LocalStun : sharedStun.Value;
        public PartBuild Build => worn.Build(SpeciesId.Moth);

        private static bool LocalHuntable
        {
            get
            {
                RunState run = RunState.Instance;
                if (run != null && run.IsDead) return false;
                // The Arena has no lineage: a finished marsh life left behind does not take the moth out of a match.
                if (GameSession.Exists && !GameSession.Instance.InArena && GameSession.Instance.GenerationComplete) return false;
                if (GameSession.Exists && GameSession.Instance.IsTransitioning) return false;
                return !GameSession.GameplayPaused;
            }
        }

        private static bool LocalStun => RunState.Instance != null && RunState.Instance.PredatorsStunned;

        /// <summary>Host only, before spawning: the owner's save lineage id, sent with its spawn request.</summary>
        public void SetLineage(int lineage) => sharedLineage.Value = lineage > 0 ? lineage : 0;

        /// <summary>Host only, before spawning: the owner's parts build, already checked by the host.</summary>
        public void SetBuild(string ids) => sharedBuild.Value = new FixedString512Bytes(ids ?? "");

        /// <summary>Host only, before spawning: the owner's blueprint payload, already validated by the host (empty for the default model).</summary>
        public void SetBlueprint(string payload) => sharedBlueprint.Value = new FixedString4096Bytes(payload ?? "");

        private void Awake()
        {
            controller = GetComponent<MothController>();
            body = GetComponent<Rigidbody>();
            worn = new WornBuild(gameObject);
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) MarshBugs.Register(this);
            sharedBuild.OnValueChanged += OnBuildChanged;
            sharedBlueprint.OnValueChanged += OnBlueprintChanged;
            ShowBlueprint();
            ShowBuild();
            if (IsOwner)
            {
                worn.TellOwnerAboutSwaps(sharedBuild.Value.ToString());
                controller.enabled = true;
                ChaseCamera chase = FindAnyObjectByType<ChaseCamera>(FindObjectsInactive.Include);
                if (chase != null) chase.SetTarget(controller);
                return;
            }

            if (body != null)
            {
                body.isKinematic = true;
                body.interpolation = RigidbodyInterpolation.None;
            }
            // A puppet never bumps the local player or wanders into anyone's catch basket.
            Collider[] colliders = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = false;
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

        private void ShowBlueprint() => WornBlueprintLook.Ensure(gameObject).Show(sharedBlueprint.Value.ToString(), SpeciesId.Moth);

        private void ShowBuild()
        {
            worn.Show(SpeciesId.Moth, sharedBuild.Value.ToString());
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
            if (!IsSpawned || !IsOwner) return;
            bool huntable = LocalHuntable;
            if (sharedHuntable.Value != huntable) sharedHuntable.Value = huntable;
            bool stun = LocalStun;
            if (sharedStun.Value != stun) sharedStun.Value = stun;
        }

        private void FixedUpdate()
        {
            if (!IsSpawned || !IsOwner) return;
            Vector3 velocity = controller.Velocity;
            if ((velocity - sharedVelocity.Value).sqrMagnitude > velocitySendThreshold * velocitySendThreshold)
                sharedVelocity.Value = velocity;
        }

        public override void OnDestroy()
        {
            MarshBugs.Unregister(this);
            base.OnDestroy();
        }
    }
}
