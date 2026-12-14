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
    /// Unlike a dragonfly puppet it keeps a trigger, so a dragonfly player's catch basket on any machine can take
    /// it under the food chain: the catch is reported to the moth's owner, whose run then dies.
    /// On the host it is listed in <see cref="MarshBugs"/>, so NPC dragonflies hunt it like any player.
    /// </summary>
    [RequireComponent(typeof(MothController))]
    public class NetworkMoth : NetworkBehaviour, IMarshBug, ICatchablePrey
    {
        [Tooltip("EP a dragonfly earns for catching a player moth.")]
        [SerializeField] private int evolutionPoints = 15;
        [Tooltip("Velocity change, in m/s, before the owner sends a new velocity to the host.")]
        [SerializeField] private float velocitySendThreshold = 0.25f;

        private readonly NetworkVariable<bool> sharedHuntable =
            new NetworkVariable<bool>(true, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<Vector3> sharedVelocity =
            new NetworkVariable<Vector3>(Vector3.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<bool> sharedStun =
            new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        private MothController controller;
        private Rigidbody body;
        private Renderer[] renderers;
        private float catchLockUntil;

        public Transform Body => transform;
        public SpeciesId Species => SpeciesId.Moth;
        public bool IsPlayerControlled => true;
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
            // A puppet never bumps the local player, but stays a trigger a dragonfly's catch basket can find.
            Collider[] colliders = GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++) colliders[i].isTrigger = true;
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

        /// <summary>
        /// A dragonfly player's basket closed on this moth (on the hunter's machine). Legal prey only: the food
        /// chain must let the hunter eat a moth, and the moth must be in play. The hunter banks the EP here.
        /// </summary>
        public int TryCatch(SpeciesId hunter, Vector3 hunterPosition)
        {
            if (!IsSpawned || IsOwner || !IsHuntable || Time.time < catchLockUntil) return -1;
            if (!FoodChain.CanPreyOn(hunter, SpeciesId.Moth)) return -1;
            // One catch per moth: the owner's run dies and its state turns unhuntable shortly after.
            catchLockUntil = Time.time + 2f;
            if (RunState.Instance != null) RunState.Instance.AddCatch(evolutionPoints, 0f);
            SetVisible(false);
            CaughtRpc(hunter, hunterPosition, transform.position);
            return evolutionPoints;
        }

        [Rpc(SendTo.Owner)]
        private void CaughtRpc(SpeciesId hunter, Vector3 hunterPosition, Vector3 victimPosition)
        {
            if (RunState.Instance == null || !LocalHuntable) return;
            RunState.Instance.KillFromThreat("Caught by a " + hunter.ToString().ToLowerInvariant(), hunterPosition, victimPosition);
        }

        public override void OnDestroy()
        {
            MarshBugs.Unregister(this);
            base.OnDestroy();
        }
    }
}
