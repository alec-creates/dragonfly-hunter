using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Network glue for the player dragonfly prefab. The owner flies it: flight input, aim assist,
    /// catching and hunger start disabled on the prefab and are switched on only for the owner,
    /// which also takes over the scene's chase camera and HUD. Every other copy is a puppet moved
    /// by the owner-authoritative NetworkTransform, with physics and triggers switched off so it
    /// never catches flies, enters the goal pond, or bumps the local player.
    /// The owner also shares what the host's flies and birds need to treat every player alike:
    /// whether this player is in play, its velocity for leading a dive, and whether its Molt Husk
    /// is stunning predators. Death and egg-laying respawn the owner here instead of leaving the marsh.
    /// </summary>
    [RequireComponent(typeof(DragonflyController))]
    public class NetworkDragonfly : NetworkBehaviour
    {
        /// <summary>What other machines should make of this player right now.</summary>
        public enum PlayState : byte
        {
            /// <summary>Flying: prey flee from it and birds may hunt it.</summary>
            Playing,
            /// <summary>A mid-run perk card is open: still in the marsh, but left alone.</summary>
            Paused,
            /// <summary>Dead, choosing an evolution, or respawning: hidden from everyone else.</summary>
            Down,
        }

        [Tooltip("Components that only the owning player runs: controller, aim assist, catcher, hunger.")]
        [SerializeField] private Behaviour[] ownerOnly;
        [Tooltip("The aim-assist lead marker. The owner detaches it into the world; other copies hide it.")]
        [SerializeField] private Transform leadMarker;
        [Tooltip("Sideways gap between players at spawn so they do not start inside each other.")]
        [SerializeField] private float spawnSpacing = 3f;
        [Tooltip("Velocity change, in m/s, before the owner sends a new velocity to the host.")]
        [SerializeField] private float velocitySendThreshold = 0.25f;

        private readonly NetworkVariable<PlayState> sharedState =
            new NetworkVariable<PlayState>(PlayState.Playing, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<Vector3> sharedVelocity =
            new NetworkVariable<Vector3>(Vector3.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<bool> sharedStun =
            new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);

        private DragonflyController controller;
        private DragonflyCatcher catcher;
        private DragonflyHunger hunger;
        private NetworkTransform networkTransform;
        private Rigidbody body;
        private Collider[] colliders;
        private Renderer[] renderers;
        private RunState boundRun;
        private Vector3 spawnPosition;
        private Quaternion spawnRotation;
        private bool markerDetached;

        /// <summary>True when flies should flee this player and birds may hunt it.</summary>
        public bool IsHuntable => CurrentState == PlayState.Playing;

        /// <summary>The owner's real velocity. Puppets have a kinematic body, so their own velocity reads zero.</summary>
        public Vector3 Velocity => IsOwner ? controller.Velocity : sharedVelocity.Value;

        /// <summary>True while this player's Molt Husk burst is stunning the predators hunting it.</summary>
        public bool StunsPredators => IsOwner ? LocalStun : sharedStun.Value;

        private PlayState CurrentState => IsOwner ? LocalState : sharedState.Value;

        private static PlayState LocalState
        {
            get
            {
                RunState run = RunState.Instance;
                if (run != null && run.IsDead) return PlayState.Down;
                if (GameSession.Exists && (GameSession.Instance.GenerationComplete || GameSession.Instance.IsTransitioning))
                    return PlayState.Down;
                return GameSession.GameplayPaused ? PlayState.Paused : PlayState.Playing;
            }
        }

        private static bool LocalStun => RunState.Instance != null && RunState.Instance.PredatorsStunned;

        private void Awake()
        {
            controller = GetComponent<DragonflyController>();
            catcher = GetComponent<DragonflyCatcher>();
            hunger = GetComponent<DragonflyHunger>();
            networkTransform = GetComponent<NetworkTransform>();
            body = GetComponent<Rigidbody>();
            colliders = GetComponentsInChildren<Collider>(true);
            renderers = GetComponentsInChildren<Renderer>(true);
        }

        public override void OnNetworkSpawn()
        {
            if (IsOwner) BecomeLocalPlayer();
            else BecomePuppet();
        }

        public override void OnNetworkDespawn()
        {
            UnbindRun();
            sharedState.OnValueChanged -= OnRemoteStateChanged;
        }

        private void BecomeLocalPlayer()
        {
            // Client ids count up from the host's 0, so each player starts a little further along.
            transform.position += Vector3.right * (spawnSpacing * OwnerClientId);
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;

            if (leadMarker != null)
            {
                leadMarker.SetParent(null, true);
                markerDetached = true;
            }

            for (int i = 0; i < ownerOnly.Length; i++)
            {
                if (ownerOnly[i] != null) ownerOnly[i].enabled = true;
            }

            boundRun = RunState.Instance;
            if (boundRun != null) boundRun.Respawned += Respawn;

            LocalDragonflyBinder.Bind(controller);
        }

        private void BecomePuppet()
        {
            if (body != null)
            {
                body.isKinematic = true;
                body.interpolation = RigidbodyInterpolation.None;
            }
            for (int i = 0; i < colliders.Length; i++) colliders[i].enabled = false;
            if (leadMarker != null) leadMarker.gameObject.SetActive(false);

            sharedState.OnValueChanged += OnRemoteStateChanged;
            SetVisible(sharedState.Value != PlayState.Down);
        }

        private void Update()
        {
            if (!IsSpawned || !IsOwner) return;

            PlayState state = LocalState;
            if (sharedState.Value != state) sharedState.Value = state;

            bool stun = LocalStun;
            if (sharedStun.Value != stun) sharedStun.Value = stun;
        }

        private void FixedUpdate()
        {
            if (!IsSpawned || !IsOwner) return;

            // Only send a meaningful change, so a steady hover or cruise costs no bandwidth.
            Vector3 velocity = controller.Velocity;
            if ((velocity - sharedVelocity.Value).sqrMagnitude > velocitySendThreshold * velocitySendThreshold)
                sharedVelocity.Value = velocity;
        }

        /// <summary>Owner only: a new life in the shared marsh starts back at this player's spawn point.</summary>
        private void Respawn()
        {
            if (networkTransform != null && networkTransform.CanCommitToTransform)
                networkTransform.Teleport(spawnPosition, spawnRotation, transform.localScale);
            else
                transform.SetPositionAndRotation(spawnPosition, spawnRotation);

            controller.ResetForNewLife(spawnPosition, spawnRotation);
            if (catcher != null) catcher.ResetForNewLife();
            if (hunger != null) hunger.ResetForNewLife();
            sharedVelocity.Value = Vector3.zero;

            // Rebinding also resets the goal pond's clutch for the new generation.
            LocalDragonflyBinder.Bind(controller);
        }

        private void OnRemoteStateChanged(PlayState previous, PlayState current) => SetVisible(current != PlayState.Down);

        private void SetVisible(bool visible)
        {
            for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = visible;
        }

        private void UnbindRun()
        {
            if (boundRun != null) boundRun.Respawned -= Respawn;
            boundRun = null;
        }

        /// <summary>
        /// Host only: the in-play player closest to a point, within range. Lets shared prey and
        /// predators react to every player rather than only the host's.
        /// </summary>
        public static NetworkDragonfly FindNearestHuntable(Vector3 from, float maxDistance)
        {
            NetworkManager manager = NetworkManager.Singleton;
            if (manager == null || !manager.IsServer) return null;

            NetworkDragonfly best = null;
            float bestSqr = maxDistance * maxDistance;
            var clients = manager.ConnectedClientsList;
            for (int i = 0; i < clients.Count; i++)
            {
                NetworkObject player = clients[i].PlayerObject;
                if (player == null || !player.TryGetComponent(out NetworkDragonfly dragonfly) || !dragonfly.IsHuntable) continue;
                float sqr = (dragonfly.transform.position - from).sqrMagnitude;
                if (sqr < bestSqr)
                {
                    bestSqr = sqr;
                    best = dragonfly;
                }
            }
            return best;
        }

        public override void OnDestroy()
        {
            UnbindRun();
            if (markerDetached && leadMarker != null) Destroy(leadMarker.gameObject);
            base.OnDestroy();
        }
    }
}
