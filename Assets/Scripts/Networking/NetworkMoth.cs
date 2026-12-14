using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Network glue for the player moth prefab, the moth's counterpart of <see cref="NetworkDragonfly"/>. The
    /// owner flies it (its <see cref="MothController"/> starts disabled and is switched on for the owner only, and
    /// takes the chase camera); every other copy is a puppet moved by the owner-authoritative NetworkTransform.
    /// Hunting it is combat: a dragonfly bites it through <see cref="PlayerCombat"/> on the host, where the moth's
    /// flee and flutter dodge count, and the moth's owner dies only when the host says it was eaten.
    /// On the host it is listed in <see cref="MarshBugs"/>, so NPC dragonflies hunt it like any player.
    /// </summary>
    [RequireComponent(typeof(MothController))]
    public class NetworkMoth : NetworkBehaviour, IMarshBug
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

        private MothController controller;
        private Rigidbody body;
        private Renderer[] renderers;

        public Transform Body => transform;
        public SpeciesId Species => SpeciesId.Moth;
        public bool IsPlayerControlled => true;
        public int LineageId => PlayerLineage.Resolve(sharedLineage.Value, this);
        public bool IsHuntable => IsOwner ? LocalHuntable : sharedHuntable.Value;
        public Vector3 Velocity => IsOwner ? controller.Velocity : sharedVelocity.Value;
        public bool StunsPredators => IsOwner ? LocalStun : sharedStun.Value;

        private static bool LocalHuntable
        {
            get
            {
                RunState run = RunState.Instance;
                if (run != null && run.IsDead) return false;
                if (GameSession.Exists && (GameSession.Instance.GenerationComplete || GameSession.Instance.IsTransitioning)) return false;
                return !GameSession.GameplayPaused;
            }
        }

        private static bool LocalStun => RunState.Instance != null && RunState.Instance.PredatorsStunned;

        /// <summary>Host only, before spawning: the owner's save lineage id, sent with its spawn request.</summary>
        public void SetLineage(int lineage) => sharedLineage.Value = lineage > 0 ? lineage : 0;

        private void Awake()
        {
            controller = GetComponent<MothController>();
            body = GetComponent<Rigidbody>();
            renderers = GetComponentsInChildren<Renderer>(true);
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) MarshBugs.Register(this);
            if (IsOwner)
            {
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
        }

        private void OnHuntableChanged(bool previous, bool current) => SetVisible(current);

        private void SetVisible(bool visible)
        {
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
