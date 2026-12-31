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
    /// is stunning predators. For looks alone it shares its growth stage and morph (<see cref="SharedLook"/>).
    /// It lives for one adult life: the live marsh asks the host to remove it when the
    /// owner's next life starts as a juvenile, and to spawn a fresh one when that juvenile molts.
    /// On the host it is listed in <see cref="MarshBugs"/>, the same list Phase 3's NPC bugs will join.
    /// Every machine finishes the model with <see cref="SpeciesLook"/>. In the Arena the host also stamps the build its match
    /// gave the player on it before spawning.
    /// </summary>
    [RequireComponent(typeof(DragonflyController))]
    public class NetworkDragonfly : NetworkBehaviour, IMarshBug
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
        // How the owner's adult looks (SharedLook): its growth stage and its morph. Cosmetic, and the owner may send anything:
        // only the puppet's model reads them, never a rule.
        private readonly NetworkVariable<byte> sharedStage =
            new NetworkVariable<byte>(SharedLook.NotSent, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly NetworkVariable<byte> sharedMorph =
            new NetworkVariable<byte>(SharedLook.DefaultMorph, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private readonly SharedStageWait stageWait = new SharedStageWait();
        private readonly NetworkVariable<FixedString64Bytes> sharedPlayerId =
            new NetworkVariable<FixedString64Bytes>(default, NetworkVariableReadPermission.Everyone, NetworkVariableWritePermission.Owner);
        private string playerId = "";
        private readonly NetworkVariable<SpeciesId> sharedSpecies = new NetworkVariable<SpeciesId>(SpeciesId.Dragonfly);
        private readonly NetworkVariable<int> sharedLineage = new NetworkVariable<int>(0);
        // Part ids of an Arena build (ArenaBuildSync); empty in the marsh, where every bug has its species' default parts.
        private readonly NetworkVariable<FixedString512Bytes> sharedArenaBuild = new NetworkVariable<FixedString512Bytes>();
        private PartBuild build;

        private DragonflyController controller;
        private Rigidbody body;
        private Collider[] colliders;
        private bool markerDetached;
        private const float UnfurlSeconds = 0.9f;
        // How far this copy may trail the owner that laid its eggs inside the pond's zone.
        private const float PondMargin = 3f;
        // How far a bird is from its catch by the time the owner's death is heard here: it climbs away at 8 m/s.
        private const float BirdCatchRange = 8f;
        private PlayerCombat combat;
        private Transform model;
        private bool hasEmerged;
        private bool goingDown;

        public Transform Body => transform;
        public SpeciesId Species => sharedSpecies.Value;
        /// <summary>The owner's Unity Gaming Services player id (also their voice id), or empty offline and in local tests.</summary>
        public string ServicesPlayerId => playerId;
        public bool IsPlayerControlled => true;
        public int LineageId => PlayerLineage.Resolve(sharedLineage.Value, this);
        public PartBuild Build => build ??= ArenaBuildSync.Resolve(Species, sharedArenaBuild.Value.ToString());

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
            combat = GetComponent<PlayerCombat>();
            model = transform.Find("Model");
            colliders = GetComponentsInChildren<Collider>(true);
            WingBuzz.Ensure(gameObject);
        }

        /// <summary>Host only, before spawning: which species this player picked.</summary>
        public void SetSpecies(SpeciesId species) => sharedSpecies.Value = species;

        /// <summary>Host only, before spawning: the owner's save lineage id, sent with its spawn request.</summary>
        public void SetLineage(int lineage) => sharedLineage.Value = lineage > 0 ? lineage : 0;

        /// <summary>Host only, before spawning into the Arena: the build its match gave this player, as part ids.</summary>
        public void SetArenaBuild(string ids) => sharedArenaBuild.Value = new FixedString512Bytes(ids ?? "");

        public override void OnNetworkSpawn()
        {
            if (IsServer) MarshBugs.Register(this);
            sharedPlayerId.OnValueChanged += OnPlayerIdChanged;
            playerId = sharedPlayerId.Value.ToString();
            SpeciesLook.Ensure(gameObject).Dress(Species);
            if (IsOwner) BecomeLocalPlayer();
            else BecomePuppet();
        }

        public override void OnNetworkDespawn()
        {
            MarshBugs.Unregister(this);
            sharedState.OnValueChanged -= OnRemoteStateChanged;
            sharedStage.OnValueChanged -= OnSharedLookChanged;
            sharedMorph.OnValueChanged -= OnSharedLookChanged;
            sharedPlayerId.OnValueChanged -= OnPlayerIdChanged;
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
            // Before the first send, so a host's bug arrives everywhere already in its size and colours.
            ShareLook();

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
            sharedStage.OnValueChanged += OnSharedLookChanged;
            sharedMorph.OnValueChanged += OnSharedLookChanged;
            // Everyone looks alike in the Arena: nothing to wait for.
            if (GameSession.Exists && GameSession.Instance.InArena) stageWait.Skip();
            ShowSharedLook();
            ShowPuppet();
        }

        private void Update()
        {
            if (!IsSpawned) return;
            if (!IsOwner)
            {
                if (goingDown) GoDown();
                WaitForLook();
                return;
            }

            PlayState state = LocalState;
            if (sharedState.Value != state) sharedState.Value = state;

            bool stun = LocalStun;
            if (sharedStun.Value != stun) sharedStun.Value = stun;

            float detect = BirdDetectScale;
            if (!Mathf.Approximately(sharedBirdDetect.Value, detect)) sharedBirdDetect.Value = detect;

            bool perched = controller.IsPerched;
            if (sharedPerched.Value != perched) sharedPerched.Value = perched;

            ShareLook();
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

        private void FixedUpdate()
        {
            if (!IsSpawned || !IsOwner) return;

            // Only send a meaningful change, so a steady hover or cruise costs no bandwidth.
            Vector3 velocity = controller.Velocity;
            if ((velocity - sharedVelocity.Value).sqrMagnitude > velocitySendThreshold * velocitySendThreshold)
                sharedVelocity.Value = velocity;
        }

        private void OnRemoteStateChanged(PlayState previous, PlayState current)
        {
            // Its last vitality can arrive in the same message, after this: Update looks, still before the frame is drawn.
            goingDown = current == PlayState.Down;
            if (!goingDown) ShowPuppet();
        }

        /// <summary>
        /// Puppet: hides the body, leaving a corpse if it died where it was. The host's vitality tells that it was eaten.
        /// Starving and giving up a life leave it untouched, but in the marsh only a bird's catch and a clutch laid in the goal pond look the
        /// same: menus are Paused, and the fades between lives come after the life is over. A bird carries its catch off,
        /// as it does a moth.
        /// </summary>
        private void GoDown()
        {
            goingDown = false;
            bool eaten = combat != null && combat.MaxVitality > 0f && combat.Vitality <= 0f;
            bool inMarsh = GameSession.Exists && !GameSession.Instance.InArena;
            bool died = eaten || (inMarsh && !MayHaveLaidEggs() && !WasTakenByBird());
            if (died && model != null && !stageWait.IsWaiting) BugCorpse.Drop(model, Velocity);
            ShowPuppet();
        }

        /// <summary>In or right by the goal pond, or no pond to rule it out with. Searches the scene, so only once a life.</summary>
        private bool MayHaveLaidEggs()
        {
            GoalPond pond = FindAnyObjectByType<GoalPond>();
            if (pond == null || !pond.TryGetComponent(out Collider zone) || !zone.enabled) return true;
            return zone.bounds.SqrDistance(transform.position) <= PondMargin * PondMargin;
        }

        /// <summary>A bird is on top of it, diving or just pulling up. Searches the scene, so only once a life.</summary>
        private bool WasTakenByBird()
        {
            BirdPredator[] birds = FindObjectsByType<BirdPredator>();
            for (int i = 0; i < birds.Length; i++)
            {
                BirdPredator.Phase phase = birds[i].CurrentPhase;
                if (phase != BirdPredator.Phase.Diving && phase != BirdPredator.Phase.Recovering) continue;
                if ((birds[i].transform.position - transform.position).sqrMagnitude <= BirdCatchRange * BirdCatchRange) return true;
            }
            return false;
        }

        /// <summary>This machine just joined: the dragonflies already here molted long ago, so their wings are open.</summary>
        protected override void OnNetworkSessionSynchronized()
        {
            hasEmerged = true;
            WingFlap wings = WingFlap.Ensure(model);
            if (wings != null) wings.Unfurl(0f);
            base.OnNetworkSessionSynchronized();
        }

        private void ShowPuppet()
        {
            bool visible = sharedState.Value != PlayState.Down && !stageWait.IsWaiting;
            SetVisible(visible);
            if (!visible || hasEmerged) return;
            // Fresh out of its molt: the wings open once, the first time anyone sees it.
            hasEmerged = true;
            WingFlap wings = WingFlap.Ensure(model);
            if (wings != null) wings.Unfurl(UnfurlSeconds);
        }

        private void SetVisible(bool visible)
        {
            // Read again each time: the species look adds renderers after Awake. Only on a state change.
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
