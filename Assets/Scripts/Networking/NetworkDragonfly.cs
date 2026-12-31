using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.UI;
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
    /// is stunning predators. It lives for one adult life: the live marsh asks the host to remove it when the
    /// owner's next life starts as a juvenile, and to spawn a fresh one when that juvenile molts.
    /// On the host it is listed in <see cref="MarshBugs"/>, the same list Phase 3's NPC bugs will join.
    /// The host stamps the owner's checked parts build on it before spawning; every machine shows it with
    /// <see cref="PartLooks"/>, so players can read each other's builds.
    /// </summary>
    [RequireComponent(typeof(DragonflyController))]
    public class NetworkDragonfly : NetworkBehaviour, IMarshBug, IPartBuildCarrier
    {
        /// <summary>What other machines should make of this player right now.</summary>
        public enum PlayState : byte
        {
            /// <summary>Flying: prey flee from it and birds may hunt it.</summary>
            Playing,
            /// <summary>A full-screen menu holds its player still: still in the marsh, but left alone.</summary>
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
        private readonly NetworkVariable<bool> sharedPerched =
            new NetworkVariable<bool>(false, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<FixedString64Bytes> sharedPlayerId =
            new NetworkVariable<FixedString64Bytes>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private string playerId = "";
        private readonly NetworkVariable<SpeciesId> sharedSpecies = new NetworkVariable<SpeciesId>(SpeciesId.Dragonfly);
        private readonly NetworkVariable<int> sharedLineage = new NetworkVariable<int>(0);
        private readonly NetworkVariable<FixedString512Bytes> sharedBuild = new NetworkVariable<FixedString512Bytes>();
        // The owner's worn Creature Editor blueprint (BlueprintPayload, checked by the host); empty = the default model.
        private readonly NetworkVariable<FixedString4096Bytes> sharedBlueprint = new NetworkVariable<FixedString4096Bytes>();
        private WornBuild worn;

        private DragonflyController controller;
        private Rigidbody body;
        private Collider[] colliders;
        private bool markerDetached;

        public Transform Body => transform;
        public SpeciesId Species => sharedSpecies.Value;
        /// <summary>The owner's Unity Gaming Services player id (also their voice id), or empty offline and in local tests.</summary>
        public string ServicesPlayerId => playerId;
        public bool IsPlayerControlled => true;
        public int LineageId => PlayerLineage.Resolve(sharedLineage.Value, this);
        public PartBuild Build => worn.Build(Species);

        /// <summary>True when flies should flee this player and birds may hunt it.</summary>
        public bool IsHuntable => CurrentState == PlayState.Playing;

        /// <summary>The owner's real velocity. Puppets have a kinematic body, so their own velocity reads zero.</summary>
        public Vector3 Velocity => IsOwner ? controller.Velocity : sharedVelocity.Value;

        /// <summary>How far birds can spot this player, from its own camouflage, parts visibility and Silent Perch. Birds run on the host, whose lineage differs.</summary>
        public float BirdDetectScale => IsOwner ? LocalInstincts.BirdSpotScale(controller.IsPerched) : sharedBirdDetect.Value;

        /// <summary>True while this player's Molt Husk burst is stunning the predators hunting it.</summary>
        public bool StunsPredators => IsOwner ? LocalStun : sharedStun.Value;

        /// <summary>True while this player rests on a perch, on every machine. The host's birds and mantises prey on it.</summary>
        public bool IsPerched => IsOwner ? controller.IsPerched : sharedPerched.Value;

        private PlayState CurrentState => IsOwner ? LocalState : sharedState.Value;

        private static PlayState LocalState
        {
            get
            {
                RunState run = RunState.Instance;
                if (run != null && run.IsDead) return PlayState.Down;
                // The marsh lineage's pending evolution screen does not apply in the Arena.
                if (GameSession.Exists && !GameSession.Instance.InArena && GameSession.Instance.GenerationComplete)
                    return PlayState.Down;
                if (GameSession.Exists && GameSession.Instance.IsTransitioning)
                    return PlayState.Down;
                return GameSession.GameplayPaused ? PlayState.Paused : PlayState.Playing;
            }
        }

        private static bool LocalStun => RunState.Instance != null && RunState.Instance.PredatorsStunned;

        private void Awake()
        {
            controller = GetComponent<DragonflyController>();
            body = GetComponent<Rigidbody>();
            colliders = GetComponentsInChildren<Collider>(true);
            worn = new WornBuild(gameObject);
            WingBuzz.Ensure(gameObject);
        }

        /// <summary>Host only, before spawning: which species this player picked.</summary>
        public void SetSpecies(SpeciesId species) => sharedSpecies.Value = species;

        /// <summary>Host only, before spawning: the owner's save lineage id, sent with its spawn request.</summary>
        public void SetLineage(int lineage) => sharedLineage.Value = lineage > 0 ? lineage : 0;

        /// <summary>Host only, before spawning: the owner's parts build, already checked by the host.</summary>
        public void SetBuild(string ids) => sharedBuild.Value = new FixedString512Bytes(ids ?? "");

        /// <summary>Host only, before spawning: the owner's blueprint payload, already validated by the host (empty for the default model).</summary>
        public void SetBlueprint(string payload) => sharedBlueprint.Value = new FixedString4096Bytes(payload ?? "");

        public override void OnNetworkSpawn()
        {
            if (IsServer) MarshBugs.Register(this);
            sharedPlayerId.OnValueChanged += OnPlayerIdChanged;
            sharedBuild.OnValueChanged += OnBuildChanged;
            sharedBlueprint.OnValueChanged += OnBlueprintChanged;
            ShowBlueprint();
            playerId = sharedPlayerId.Value.ToString();
            ShowBuild();
            if (IsOwner)
            {
                BecomeLocalPlayer();
                worn.TellOwnerAboutSwaps(sharedBuild.Value.ToString());
            }
            else BecomePuppet();
        }

        public override void OnNetworkDespawn()
        {
            MarshBugs.Unregister(this);
            sharedState.OnValueChanged -= OnRemoteStateChanged;
            sharedPlayerId.OnValueChanged -= OnPlayerIdChanged;
            sharedBuild.OnValueChanged -= OnBuildChanged;
            sharedBlueprint.OnValueChanged -= OnBlueprintChanged;
        }

        private void OnBuildChanged(FixedString512Bytes previous, FixedString512Bytes current) => ShowBuild();

        private void OnBlueprintChanged(FixedString4096Bytes previous, FixedString4096Bytes current) => ShowBlueprint();

        private void ShowBlueprint() => WornBlueprintLook.Ensure(gameObject).Show(sharedBlueprint.Value.ToString(), Species);

        private void ShowBuild()
        {
            worn.Show(Species, sharedBuild.Value.ToString());
            // New part pieces start visible: a hidden puppet keeps them hidden.
            if (!IsOwner) SetVisible(sharedState.Value != PlayState.Down);
        }

        private void OnPlayerIdChanged(FixedString64Bytes previous, FixedString64Bytes current) => playerId = current.ToString();

        private void BecomeLocalPlayer()
        {
            if (leadMarker != null)
            {
                leadMarker.SetParent(null, true);
                markerDetached = true;
            }

            for (int i = 0; i < ownerOnly.Length; i++)
            {
                if (ownerOnly[i] != null) ownerOnly[i].enabled = true;
            }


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

            float detect = BirdDetectScale;
            if (!Mathf.Approximately(sharedBirdDetect.Value, detect)) sharedBirdDetect.Value = detect;

            bool perched = controller.IsPerched;
            if (sharedPerched.Value != perched) sharedPerched.Value = perched;
        }

        private void FixedUpdate()
        {
            if (!IsSpawned || !IsOwner) return;

            // Only send a meaningful change, so a steady hover or cruise costs no bandwidth.
            Vector3 velocity = controller.Velocity;
            if ((velocity - sharedVelocity.Value).sqrMagnitude > velocitySendThreshold * velocitySendThreshold)
                sharedVelocity.Value = velocity;
        }

        private void OnRemoteStateChanged(PlayState previous, PlayState current) => SetVisible(current != PlayState.Down);

        private void SetVisible(bool visible)
        {
            // Read again each time: the parts build adds renderers after Awake. Only on a state change.
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = visible;
        }

        public override void OnDestroy()
        {
            MarshBugs.Unregister(this);
            if (markerDetached && leadMarker != null) Destroy(leadMarker.gameObject);
            base.OnDestroy();
        }
    }
}
