using System;
using System.Collections.Generic;
using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// A fly that crosses its box in long straight legs (<see cref="StraightFlight"/>) and never dodges: the easy prey
    /// tier, which a fair prediction nearly always catches. Its velocity is public so the lead indicator can predict where it
    /// will be. Trickier prey moves itself (Use Custom Movement).
    /// In a network session the host moves every fly; clients only display it (a NetworkTransform carries the motion),
    /// work out its velocity from that motion, and ask the host for a fly they catch. The fly vanishes at once there, but
    /// it feeds the catcher only when the host answers that nobody else had it first.
    /// A new fly grows in from nothing on every machine instead of popping into view. Hazard plants can hold a fly
    /// (a sundew) or eat it (a snap trap) where the world is decided.
    /// </summary>
    public class FlyPrey : NetworkBehaviour, ICatchablePrey
    {
        [Header("Flight")]
        [SerializeField] private float speed = 5.5f;
        [SerializeField] private float turnRate = 6f;
        [SerializeField] private Vector3 areaCentre = new Vector3(0f, 4f, 0f);
        [SerializeField] private Vector3 areaHalfSize = new Vector3(30f, 3.5f, 30f);

        [Header("Custom movement")]
        [Tooltip("Turn on when another component moves this fly. Call SetExternalVelocity so the lead marker can predict it. Leave off for the built-in buzz. Custom movement should stop while GameSession.GameplayPaused is set.")]
        [SerializeField] private bool useCustomMovement;

        /// <summary>
        /// Metres between a client's dragonfly and the fly it claims, as the host sees them. Generous on purpose: at a 34 m/s
        /// intercept the host's copy trails by about 17 m on half a second of lag, and the fly has moved on by several more.
        /// </summary>
        private const float MaxClaimDistance = 30f;

        public event Action<FlyPrey> Caught;

        private static readonly List<FlyPrey> active = new List<FlyPrey>();

        /// <summary>Every fly switched on in the loaded scenes, on every machine. Hazard plants check them on the host.</summary>
        public static IReadOnlyList<FlyPrey> Active => active;

        // Domain reload is off in this project: start each play session with an empty list.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => active.Clear();

        public Vector3 Velocity { get; private set; }
        public bool UsesCustomMovement => useCustomMovement;
        public Vector3 AreaCentre => areaCentre;
        public Vector3 AreaHalfSize => areaHalfSize;
        /// <summary>True on a client: the host moves this fly and custom movement must not run here.</summary>
        public bool IsRemoteCopy => IsSpawned && !NetSession.HasWorldAuthority;
        /// <summary>True for rare prey (it carries a <see cref="RarePreyGene"/>); everything else counts as common prey.</summary>
        public bool IsRare => rareGene != null;

        private DragonflyController hunter;
        private Vector3 heading;
        private RarePreyGene rareGene;
        private float legTimer;
        private bool isCaught;
        // On a client: who caught this fly and how, until the host answers.
        private DragonflyCatcher claimant;
        private bool claimedOnIntercept;
        private Vector3 lastPosition;
        // On a client: a refused fly slides back to where the host has it until then, which is not flight.
        private float settledAt;
        private const float SettleSeconds = 0.25f;
        private float holdLeft;
        private Vector3 fullScale = Vector3.one;
        private float growStarted = -1f;

        /// <summary>Seconds a new fly takes to grow from nothing to full size. Read from the food regrowth settings.</summary>
        private static float GrowInSeconds => FoodRegrowthSettings.Load().TuningFor(FoodKind.Fly).GrowInSeconds;

        /// <summary>True once caught or eaten: it is on its way out.</summary>
        public bool IsGone => isCaught;

        /// <summary>Custom flight writes the velocity the intercept marker predicts from.</summary>
        public void SetExternalVelocity(Vector3 velocity) => Velocity = velocity;

        private void Awake()
        {
            rareGene = GetComponentInChildren<RarePreyGene>(true);
            fullScale = transform.localScale;
            // A custom mover brings the look that suits how it flies.
            if (!useCustomMovement) RigAnimator.Ensure<FlyBuzz>(gameObject, transform);
        }

        private void OnEnable()
        {
            if (!active.Contains(this)) active.Add(this);
            // Scale is not networked, so each machine grows its own copy in.
            if (GrowInSeconds > 0f)
            {
                growStarted = Time.time;
                transform.localScale = fullScale * 0.01f;
            }
        }

        private void OnDisable()
        {
            active.Remove(this);
            if (growStarted >= 0f)
            {
                growStarted = -1f;
                transform.localScale = fullScale;
            }
        }

        private void GrowIn()
        {
            if (growStarted < 0f) return;
            float seconds = GrowInSeconds;
            float t = seconds > 0f ? (Time.time - growStarted) / seconds : 1f;
            if (t >= 1f)
            {
                growStarted = -1f;
                transform.localScale = fullScale;
                return;
            }
            // Ease out: quick to start, settling softly at full size.
            float eased = 1f - (1f - t) * (1f - t) * (1f - t);
            transform.localScale = fullScale * Mathf.Max(0.01f, eased);
        }

        /// <summary>Where the world is decided: a sundew holds this fly still for a moment. Custom movers ignore it.</summary>
        public void Hold(float seconds)
        {
            if (seconds > holdLeft) holdLeft = seconds;
        }

        /// <summary>
        /// Where the world is decided: a hazard plant (a snap trap) ate this fly. Nobody earns anything; the spawner hears
        /// it was caught and grows a new one later.
        /// </summary>
        public void TakeByPlant()
        {
            if (isCaught || IsRemoteCopy) return;
            isCaught = true;
            Caught?.Invoke(this);
            NetSession.Remove(gameObject);
        }

        public void Configure(Vector3 centre, Vector3 halfSize)
        {
            areaCentre = centre;
            areaHalfSize = halfSize;
        }

        private void Start()
        {
            lastPosition = transform.position;
            hunter = FindAnyObjectByType<DragonflyController>(FindObjectsInactive.Include);
            if (useCustomMovement) return;
            heading = UnityEngine.Random.onUnitSphere;
            heading.y *= 0.3f;
            heading.Normalize();
            PickNewLeg();
        }

        private void Update()
        {
            GrowIn();
            if (IsRemoteCopy)
            {
                TrackRemoteVelocity();
                return;
            }

            // One player's menu or death screen must not freeze the shared marsh for everyone else.
            if (GameSession.GameplayPaused && !NetSession.IsActive)
            {
                Velocity = Vector3.zero;
                return;
            }

            if (useCustomMovement) return;

            float dt = Time.deltaTime;
            if (holdLeft > 0f)
            {
                holdLeft -= dt;
                Velocity = Vector3.zero;
                return;
            }
            legTimer -= dt;
            if (legTimer <= 0f) PickNewLeg();
            Vector3 velocity = Vector3.Slerp(Velocity.sqrMagnitude > 0.01f ? Velocity.normalized : heading, heading, turnRate * dt) * speed;

            Velocity = velocity;
            transform.position += velocity * dt;
            if (velocity.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(velocity);
        }

        private void TrackRemoteVelocity()
        {
            float dt = Time.deltaTime;
            Vector3 position = transform.position;
            if (Time.time < settledAt) Velocity = Vector3.zero;
            else if (dt > 0f) Velocity = (position - lastPosition) / dt;
            lastPosition = position;
        }

        private void PickNewLeg()
        {
            // Picking points (not directions) keeps flies inside the box.
            Vector3 point = StraightFlight.NextPoint(transform.position, areaCentre, areaHalfSize,
                UnityEngine.Random.value, UnityEngine.Random.value, UnityEngine.Random.value);
            Vector3 toPoint = point - transform.position;
            if (toPoint.sqrMagnitude > 0.01f) heading = toPoint.normalized;
            legTimer = StraightFlight.LegSeconds(toPoint.magnitude, speed, UnityEngine.Random.value);
        }

        /// <summary>
        /// The bug within <paramref name="radius"/> that custom movement should flee: the nearest huntable bug in a
        /// network session (host only; players now, NPC bugs too from Phase 3), or the scene's dragonfly offline.
        /// </summary>
        public bool TryFindHunter(float radius, out Vector3 position)
        {
            if (NetSession.IsActive)
            {
                IMarshBug bug = MarshBugs.FindNearestHuntable(transform.position, radius);
                position = bug != null ? bug.Body.position : Vector3.zero;
                return bug != null;
            }

            // A switched-off dragonfly (still a nymph in the live marsh) is no threat.
            bool inPlay = hunter != null && hunter.isActiveAndEnabled;
            position = inPlay ? hunter.transform.position : Vector3.zero;
            return inPlay && (position - transform.position).sqrMagnitude < radius * radius;
        }

        /// <summary>Flies and NPC moths are fair game for a dragonfly. Other hunters leave them alone.</summary>
        public bool TryCatch(SpeciesId hunter, Vector3 hunterPosition)
        {
            if (hunter != SpeciesId.Dragonfly || isCaught) return false;
            isCaught = true;
            if (IsRemoteCopy)
            {
                // Hide it now so the catch feels instant; the host's despawn removes it shortly after.
                RequestCatchRpc();
                gameObject.SetActive(false);
                return true;
            }

            Caught?.Invoke(this);
            NetSession.Remove(gameObject);
            return true;
        }

        /// <summary>
        /// Pays <paramref name="catcher"/> for the catch it just made: at once where the world is decided, and on a client
        /// when the host confirms it.
        /// </summary>
        public void Credit(DragonflyCatcher catcher, bool onIntercept)
        {
            if (IsRemoteCopy)
            {
                claimant = catcher;
                claimedOnIntercept = onIntercept;
                catcher.OpenClaim();
                return;
            }
            Pay(catcher, onIntercept);
        }

        private void Pay(DragonflyCatcher catcher, bool onIntercept)
        {
            // The life can end while the host's answer is on its way, by death or by laying eggs: its recap is written.
            if (RunState.Instance != null
                && (RunState.Instance.IsDead || (GameSession.Exists && GameSession.Instance.GenerationComplete))) return;
            if (rareGene != null) rareGene.NotifyCaught();
            catcher.TakeCredit(new FlyCatch(onIntercept, IsRare));
        }

        [Rpc(SendTo.Server)]
        private void RequestCatchRpc(RpcParams rpcParams = default)
        {
            // Two players can reach the same fly in the same moment; the first request wins and the other gets no answer.
            if (isCaught) return;
            ulong sender = rpcParams.Receive.SenderClientId;
            if (!MayClaim(sender))
            {
                CatchRefusedRpc(RpcTarget.Single(sender, RpcTargetUse.Temp));
                return;
            }
            isCaught = true;
            DragonflyAnimator.ShowCatch(NetworkManager.ConnectedClients[sender].PlayerObject.transform);
            // Sent before the despawn on the same reliable channel, so the fly is still there to hear it.
            CatchConfirmedRpc(RpcTarget.Single(sender, RpcTargetUse.Temp));
            Caught?.Invoke(this);
            NetSession.Remove(gameObject);
        }

        /// <summary>Host: the sender plays a dragonfly that is not dead here and could have reached this fly. A paused one may: its menu can open while the claim travels.</summary>
        private bool MayClaim(ulong clientId)
        {
            if (!NetworkManager.ConnectedClients.TryGetValue(clientId, out NetworkClient client)) return false;
            NetworkObject player = client.PlayerObject;
            if (player == null || !player.TryGetComponent(out NetworkDragonfly _) || !player.TryGetComponent(out PlayerCombat combat)) return false;
            // The vitals hatch a moment after the player is in play; until then nothing can have killed it.
            if (combat.Vitals.Hatched && !combat.Vitals.IsAlive) return false;
            return (player.transform.position - transform.position).sqrMagnitude <= MaxClaimDistance * MaxClaimDistance;
        }

        /// <summary>The host turned this client's claim down: the fly was never caught, so it shows again and can be tried again.</summary>
        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void CatchRefusedRpc(RpcParams rpcParams)
        {
            LoseClaim();
            isCaught = false;
            Velocity = Vector3.zero;
            settledAt = Time.time + SettleSeconds;
            gameObject.SetActive(true);
        }

        [Rpc(SendTo.SpecifiedInParams, InvokePermission = RpcInvokePermission.Server)]
        private void CatchConfirmedRpc(RpcParams rpcParams)
        {
            DragonflyCatcher catcher = claimant;
            claimant = null;
            if (catcher == null) return;
            catcher.CloseClaim();
            Pay(catcher, claimedOnIntercept);
        }

        public override void OnNetworkDespawn()
        {
            // Gone without an answer: somebody else had it first.
            bool lostClaim = claimant != null;
            LoseClaim();
            // The host knows who took it and has shown that already. Here it is a guess, unless this player got it.
            // A fly a plant ate can still look like a grab: nothing says so to a client.
            if (IsServer || (isCaught && !lostClaim)) return;
            bool isBug = TryGetComponent(out NpcBug _);
            DragonflyAnimator.ShowLikelyCatch(transform.position, isBug, isBug && !lostClaim);
        }

        private void LoseClaim()
        {
            if (claimant != null)
            {
                claimant.CloseClaim();
                claimant.LoseCatch();
                // Unless its legs have closed on another fly since.
                if (!claimant.MealOnTheWay && claimant.TryGetComponent(out DragonflyAnimator animator)) animator.LoseCatch();
            }
            claimant = null;
        }
    }
}
