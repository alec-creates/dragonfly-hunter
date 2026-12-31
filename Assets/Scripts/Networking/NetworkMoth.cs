using DragonflyHunter.Adult;
using DragonflyHunter.Core;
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
    /// Like the dragonfly, it carries the build the host's match gave it in the Arena.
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
        // Part ids of an Arena build (ArenaBuildSync); empty in the marsh, where every bug has its species' default parts.
        private readonly NetworkVariable<FixedString512Bytes> sharedArenaBuild = new NetworkVariable<FixedString512Bytes>();
        private PartBuild build;

        private MothController controller;
        private Rigidbody body;

        public Transform Body => transform;
        public SpeciesId Species => SpeciesId.Moth;
        public bool IsPlayerControlled => true;
        public int LineageId => PlayerLineage.Resolve(sharedLineage.Value, this);
        public bool IsHuntable => IsOwner ? LocalHuntable : sharedHuntable.Value;
        public Vector3 Velocity => IsOwner ? controller.Velocity : sharedVelocity.Value;
        public bool StunsPredators => IsOwner ? LocalStun : sharedStun.Value;
        public PartBuild Build => build ??= ArenaBuildSync.Resolve(SpeciesId.Moth, sharedArenaBuild.Value.ToString());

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

        /// <summary>Host only, before spawning into the Arena: the build its match gave this player, as part ids.</summary>
        public void SetArenaBuild(string ids) => sharedArenaBuild.Value = new FixedString512Bytes(ids ?? "");

        private void Awake()
        {
            controller = GetComponent<MothController>();
            body = GetComponent<Rigidbody>();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) MarshBugs.Register(this);
            SpeciesLook.Ensure(gameObject).Dress(SpeciesId.Moth);
            // The pieces inside the model: the controller banks the model itself.
            RigAnimator.Ensure<MothFlutter>(gameObject, transform.Find("Model"));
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
            // Read again each time: the species look adds renderers after Awake. Only on a state change.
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
