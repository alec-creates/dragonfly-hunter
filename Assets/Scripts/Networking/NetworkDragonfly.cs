using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using Unity.Collections;
using Unity.Netcode;
using Unity.Netcode.Components;
using Unity.Services.Authentication;
using Unity.Services.Core;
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
    /// On the host it is listed in <see cref="MarshBugs"/>, the same list Phase 3's NPC bugs will join.
    /// </summary>
    [RequireComponent(typeof(DragonflyController))]
    public class NetworkDragonfly : NetworkBehaviour, IMarshBug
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
        [Tooltip("Velocity change, in m/s, before the owner sends a new velocity to the host.")]
        [SerializeField] private float velocitySendThreshold = 0.25f;

        private readonly NetworkVariable<PlayState> sharedState =
            new NetworkVariable<PlayState>(PlayState.Playing, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<Vector3> sharedVelocity =
            new NetworkVariable<Vector3>(Vector3.zero, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<bool> sharedStun =
            new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<float> sharedBirdDetect =
            new NetworkVariable<float>(1f, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<FixedString64Bytes> sharedPlayerId =
            new NetworkVariable<FixedString64Bytes>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private string playerId = "";
        private readonly NetworkVariable<SpeciesId> sharedSpecies = new NetworkVariable<SpeciesId>(SpeciesId.Dragonfly);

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

        public Transform Body => transform;
        public SpeciesId Species => sharedSpecies.Value;
        /// <summary>The owner's Unity Gaming Services player id (also their voice id), or empty offline and in local tests.</summary>
        public string ServicesPlayerId => playerId;
        public bool IsPlayerControlled => true;

        /// <summary>True when flies should flee this player and birds may hunt it.</summary>
        public bool IsHuntable => CurrentState == PlayState.Playing;

        /// <summary>The owner's real velocity. Puppets have a kinematic body, so their own velocity reads zero.</summary>
        public Vector3 Velocity => IsOwner ? controller.Velocity : sharedVelocity.Value;

        /// <summary>How far birds can spot this player, from its own lineage's camouflage. Birds run on the host, whose lineage differs.</summary>
        public float BirdDetectScale => IsOwner ? Traits.Get(Stat.BirdDetect) : sharedBirdDetect.Value;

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

        /// <summary>Host only, before spawning: which species this player picked.</summary>
        public void SetSpecies(SpeciesId species) => sharedSpecies.Value = species;

        public override void OnNetworkSpawn()
        {
            if (IsServer) MarshBugs.Register(this);
            sharedPlayerId.OnValueChanged += OnPlayerIdChanged;
            playerId = sharedPlayerId.Value.ToString();
            if (IsOwner) BecomeLocalPlayer();
            else BecomePuppet();
        }

        public override void OnNetworkDespawn()
        {
            MarshBugs.Unregister(this);
            UnbindRun();
            sharedState.OnValueChanged -= OnRemoteStateChanged;
            sharedPlayerId.OnValueChanged -= OnPlayerIdChanged;
        }

        private void OnPlayerIdChanged(FixedString64Bytes previous, FixedString64Bytes current) => playerId = current.ToString();

        private void BecomeLocalPlayer()
        {
            // The host already placed this bug at its spawn point (MarshPlayerSpawner); in-place respawns return here.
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

            // Lets other players match this bug to its voice for the talking icon and per-player mute.
            if (UnityServices.State == ServicesInitializationState.Initialized && AuthenticationService.Instance.IsSignedIn)
            {
                playerId = AuthenticationService.Instance.PlayerId;
                sharedPlayerId.Value = new FixedString64Bytes(playerId);
            }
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

            float detect = Traits.Get(Stat.BirdDetect);
            if (!Mathf.Approximately(sharedBirdDetect.Value, detect)) sharedBirdDetect.Value = detect;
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

        public override void OnDestroy()
        {
            MarshBugs.Unregister(this);
            UnbindRun();
            if (markerDetached && leadMarker != null) Destroy(leadMarker.gameObject);
            base.OnDestroy();
        }
    }
}
