using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// A bird that circles high above the marsh and dives at the dragonfly when it flies below.
    /// The dive aims at where the dragonfly is going, but the bird can only turn so fast,
    /// so a well-timed dart to the side makes it miss. After a dive it climbs back and rests.
    /// The circle is centred on wherever the bird is placed or spawned.
    /// In a network session only the host runs the bird: it hunts the nearest in-play player, a
    /// NetworkTransform shows it to clients, and the threat and catch reach the hunted player
    /// alone, so one player's danger never shakes the other player's screen. Each player's own
    /// state decides whether it can be hunted, whether its Molt Husk stuns the bird, and the
    /// velocity the dive leads it by.
    /// </summary>
    public class BirdPredator : NetworkBehaviour
    {
        private enum State { Circle, Dive, Recover }

        [Header("Circling")]
        [SerializeField] private float circleRadius = 14f;
        [SerializeField] private float circleHeight = 18f;
        [SerializeField] private float circleSpeed = 9f;

        [Header("Diving")]
        [SerializeField] private float detectRange = 24f;
        [SerializeField] private float diveSpeed = 19f;
        [Tooltip("How sharply the bird can correct its dive. Lower = easier to dodge.")]
        [SerializeField] private float diveTurnDegreesPerSecond = 70f;
        [SerializeField] private float maxDiveSeconds = 3f;
        [SerializeField] private float catchRadius = 1.1f;

        [Header("Recovery")]
        [SerializeField] private float recoverSpeed = 8f;
        [SerializeField] private float restSeconds = 3f;

        [Header("Threat")]
        [Tooltip("Threat while the bird can see the dragonfly but has not dived.")]
        [SerializeField] private float lockThreat = 0.34f;
        [Tooltip("Threat at the start of a dive. It ramps from here to 1 at catch range.")]
        [SerializeField] private float diveThreatFloor = 0.72f;
        [Tooltip("Threat filled by hunting past the egg quota, even before the bird has sight. Reaches this at four extra flies.")]
        [SerializeField] private float clutchThreatAtFourFlies = 0.3f;

        [Header("Clutch pressure")]
        [Tooltip("How much each fly past the egg quota shortens the rest between dives, as a fraction of restSeconds.")]
        [SerializeField] private float restReductionPerExtraFly = 0.12f;
        [SerializeField] private float maxRestReduction = 0.6f;
        [Tooltip("Extra detection range per fly past the quota, as a fraction of detectRange.")]
        [SerializeField] private float detectBonusPerExtraFly = 0.08f;
        [SerializeField] private float maxDetectBonus = 0.5f;
        [Tooltip("Extra dive speed per fly past the quota, as a fraction of diveSpeed.")]
        [SerializeField] private float diveSpeedBonusPerExtraFly = 0.05f;
        [SerializeField] private float maxDiveSpeedBonus = 0.25f;

        private DragonflyController prey;
        private NetworkDragonfly preyNetwork;
        private GoalPond goal;
        private DragonflyCatcher clutchCatcher;
        private Vector3 centre;
        private Vector3 velocity;
        private State state = State.Circle;
        private float angle;
        private float timer;
        private float threat;
        private bool hadSight;

        // What clients need to show this bird's danger to the player it is hunting.
        private readonly NetworkVariable<float> sharedThreat = new NetworkVariable<float>();
        private readonly NetworkVariable<bool> sharedDiving = new NetworkVariable<bool>();
        private readonly NetworkVariable<ulong> sharedTarget = new NetworkVariable<ulong>(ulong.MaxValue);

        /// <summary>Diving at this machine's player.</summary>
        public bool IsDiving
        {
            get
            {
                if (IsSpawned && !IsServer) return sharedDiving.Value && TargetsLocalClient;
                return state == State.Dive && PreyIsLocal;
            }
        }

        /// <summary>
        /// Danger to this machine's player: 0 while circling unseen, a lock level once the bird has
        /// sight, up to 1 at the bottom of a dive. 0 while it hunts another player.
        /// </summary>
        public float Threat
        {
            get
            {
                if (IsSpawned && !IsServer) return TargetsLocalClient ? sharedThreat.Value : 0f;
                return PreyIsLocal ? threat : 0f;
            }
        }

        private bool TargetsLocalClient => sharedTarget.Value == NetworkManager.LocalClientId;
        private bool PreyIsLocal => prey != null && NetSession.IsLocallyOwned(prey);

        private void Start()
        {
            goal = FindAnyObjectByType<GoalPond>();
            if (!NetSession.IsActive) SetPrey(FindAnyObjectByType<DragonflyController>(FindObjectsInactive.Include));
            centre = new Vector3(transform.position.x, 0f, transform.position.z);
            angle = Random.Range(0f, Mathf.PI * 2f);
            timer = restSeconds;
        }

        private void Update()
        {
            // Clients only display the bird; the host's NetworkTransform moves it.
            if (!NetSession.HasWorldAuthority) return;

            // A network session never pauses: one player's menu must not freeze the marsh for the other.
            if (GameSession.GameplayPaused && !NetSession.IsActive)
            {
                velocity = Vector3.zero;
                threat = 0f;
                hadSight = false;
                return;
            }

            if (NetSession.IsActive && state == State.Circle) PickNearestPlayer();

            float dt = Time.deltaTime;
            switch (state)
            {
                case State.Circle: Circle(dt); break;
                case State.Dive: Dive(dt); break;
                case State.Recover: Recover(dt); break;
            }

            if (velocity.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(velocity);
            PublishThreat();
            ShareThreat();
        }

        private void SetPrey(DragonflyController dragonfly)
        {
            if (dragonfly == prey) return;
            prey = dragonfly;
            preyNetwork = prey != null ? prey.GetComponent<NetworkDragonfly>() : null;
            clutchCatcher = prey != null ? prey.GetComponent<DragonflyCatcher>() : null;
            hadSight = false;
        }

        /// <summary>Host only: hunt whichever in-play player is closest, while circling. Dead or busy players are skipped.</summary>
        private void PickNearestPlayer()
        {
            // Only player bugs for now: threat feedback and catches are routed to a player's client.
            IMarshBug nearest = MarshBugs.FindNearestHuntable(transform.position, float.MaxValue, playersOnly: true);
            SetPrey(nearest != null ? nearest.Body.GetComponent<DragonflyController>() : null);
        }

        private void ShareThreat()
        {
            if (!IsSpawned) return;
            sharedThreat.Value = threat;
            sharedDiving.Value = state == State.Dive;
            sharedTarget.Value = prey != null && prey.TryGetComponent(out NetworkObject target) ? target.OwnerClientId : ulong.MaxValue;
        }

        /// <summary>Sends a threat beat to the hunted player: straight to RunState here, or by RPC to a client.</summary>
        private void RaiseBeat(ThreatBeat beat)
        {
            if (PreyIsLocal)
            {
                if (RunState.Instance != null) RunState.Instance.RaiseFeedback(beat);
                return;
            }
            if (TryGetPreyClient(out ulong clientId)) BeatRpc(beat, RpcTarget.Single(clientId, RpcTargetUse.Temp));
        }

        private void CatchPrey()
        {
            Vector3 victim = prey.transform.position;
            if (PreyIsLocal)
            {
                if (RunState.Instance != null) RunState.Instance.KillFromThreat("Caught by a bird", transform.position, victim);
                return;
            }
            if (TryGetPreyClient(out ulong clientId)) CaughtRpc(transform.position, victim, RpcTarget.Single(clientId, RpcTargetUse.Temp));
        }

        private bool TryGetPreyClient(out ulong clientId)
        {
            clientId = 0;
            if (!IsSpawned || prey == null || !prey.TryGetComponent(out NetworkObject target)) return false;
            clientId = target.OwnerClientId;
            return true;
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void BeatRpc(ThreatBeat beat, RpcParams rpcParams)
        {
            if (RunState.Instance != null) RunState.Instance.RaiseFeedback(beat);
        }

        [Rpc(SendTo.SpecifiedInParams)]
        private void CaughtRpc(Vector3 birdPosition, Vector3 victimPosition, RpcParams rpcParams)
        {
            if (RunState.Instance != null) RunState.Instance.KillFromThreat("Caught by a bird", birdPosition, victimPosition);
        }

        private Vector3 CirclePoint() =>
            centre + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * circleRadius + Vector3.up * circleHeight;

        private void Circle(float dt)
        {
            angle += circleSpeed / circleRadius * dt;
            MoveTowards(CirclePoint(), circleSpeed * 1.5f, dt);

            // Extra flies past the egg quota shorten this rest immediately, not only on the next cycle.
            // A husk stun pauses the countdown so the bird cannot dive the instant the stun ends.
            if (!PredatorsStunned) timer -= dt * RestUrgency;
            if (timer <= 0f && CanSeePrey())
            {
                state = State.Dive;
                timer = maxDiveSeconds;
                velocity = (prey.transform.position - transform.position).normalized * ScaledDiveSpeed;
                // PublishThreat sees Dive and will not also emit a lock on this frame.
                RaiseBeat(ThreatBeat.PredatorDive);
            }
        }

        private void Dive(float dt)
        {
            if (prey == null || PreyOffLimits() || PredatorsStunned)
            {
                state = State.Recover;
                return;
            }

            float speed = ScaledDiveSpeed;
            Vector3 aim = InterceptAssist.PredictIntercept(transform.position, speed, prey.transform.position, PreyVelocity);
            Vector3 desired = (aim - transform.position).normalized * speed;
            velocity = Vector3.RotateTowards(velocity, desired, diveTurnDegreesPerSecond * Mathf.Deg2Rad * dt, 0f);
            transform.position += velocity * dt;

            Vector3 toPrey = prey.transform.position - transform.position;
            if (toPrey.magnitude <= catchRadius)
            {
                CatchPrey();
                state = State.Recover;
                return;
            }

            // Give up when the dive runs long, nears the water, or has clearly overshot.
            timer -= dt;
            bool overshot = Vector3.Dot(velocity, toPrey) < 0f && toPrey.magnitude > 3f;
            if (timer <= 0f || transform.position.y < 0.8f || overshot) state = State.Recover;
        }

        private void Recover(float dt)
        {
            // Climb back to the nearest point of the circle instead of chasing the moving circle point:
            // that point travels at circleSpeed, faster than recoverSpeed, so the bird used to chase it forever
            // and never dived again.
            Vector3 flat = transform.position - centre;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.01f) angle = Mathf.Atan2(flat.z, flat.x);
            Vector3 target = CirclePoint();
            MoveTowards(target, recoverSpeed, dt);
            if ((target - transform.position).sqrMagnitude < 1f)
            {
                state = State.Circle;
                timer = restSeconds;
            }
        }

        private void MoveTowards(Vector3 target, float speed, float dt)
        {
            Vector3 next = Vector3.MoveTowards(transform.position, target, speed * dt);
            velocity = dt > 0f ? (next - transform.position) / dt : Vector3.zero;
            transform.position = next;
        }

        private void PublishThreat()
        {
            float clutch = ClutchThreat;

            if (state == State.Dive && prey != null && !PreyOffLimits())
            {
                hadSight = false;
                float range = detectRange * DetectScale * PreyCamouflage;
                float span = range - catchRadius;
                float dist = (prey.transform.position - transform.position).magnitude;
                float closeness = span > 0.01f ? 1f - Mathf.Clamp01((dist - catchRadius) / span) : 1f;
                threat = Mathf.Clamp01(Mathf.Max(Mathf.Lerp(diveThreatFloor, 1f, closeness), clutch));
                return;
            }

            if (state == State.Circle && CanSeePrey())
            {
                threat = Mathf.Clamp01(Mathf.Max(lockThreat, clutch));
                if (!hadSight)
                {
                    hadSight = true;
                    RaiseBeat(ThreatBeat.PredatorLock);
                }
                return;
            }

            hadSight = false;
            // Past the egg quota the marsh stays uneasy even while the bird is still circling out of sight.
            threat = clutch;
        }

        private float ClutchThreat => Mathf.Clamp01(ExtraFlies / 4f) * clutchThreatAtFourFlies;

        private bool CanSeePrey()
        {
            if (prey == null || PreyOffLimits()) return false;
            Vector3 to = prey.transform.position - transform.position;
            if (PredatorsStunned) return false;
            return to.magnitude <= detectRange * DetectScale * PreyCamouflage
                && prey.transform.position.y < transform.position.y - 1f;
        }

        private bool PreyIsNetworked => preyNetwork != null && preyNetwork.IsSpawned;

        /// <summary>
        /// Death, an evolution screen, or a menu puts the prey out of reach: its owner's state online, this machine's
        /// offline. Offline, a dragonfly that is switched off (still a nymph in the live marsh) is out of reach too.
        /// </summary>
        private bool PreyOffLimits() =>
            PreyIsNetworked ? !preyNetwork.IsHuntable : GameSession.GameplayPaused || !prey.isActiveAndEnabled;

        /// <summary>The hunted player's Molt Husk burst stuns this bird; another player's burst does not.</summary>
        private bool PredatorsStunned
        {
            get
            {
                if (PreyIsNetworked) return preyNetwork.StunsPredators;
                return RunState.Instance != null && RunState.Instance.PredatorsStunned;
            }
        }

        /// <summary>The hunted player's own bird-detection multiplier (camouflage mutations), not the host's.</summary>
        private float PreyCamouflage => PreyIsNetworked ? preyNetwork.BirdDetectScale : Traits.Get(Stat.BirdDetect);

        /// <summary>A puppet's kinematic body reports no velocity, so networked players use the owner's shared one.</summary>
        private Vector3 PreyVelocity => PreyIsNetworked ? preyNetwork.Velocity : prey.Velocity;

        private int ExtraFlies
        {
            get
            {
                if (goal == null || clutchCatcher == null) return 0;
                return ClutchBonus.ExtraFlies(clutchCatcher.CatchCount, goal.FliesNeeded);
            }
        }

        private float RestUrgency
        {
            get
            {
                float reduction = Mathf.Min(maxRestReduction, ExtraFlies * restReductionPerExtraFly);
                return 1f / Mathf.Max(0.25f, 1f - reduction);
            }
        }

        private float DetectScale => 1f + Mathf.Min(maxDetectBonus, ExtraFlies * detectBonusPerExtraFly);

        private float ScaledDiveSpeed => diveSpeed * (1f + Mathf.Min(maxDiveSpeedBonus, ExtraFlies * diveSpeedBonusPerExtraFly));

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, detectRange);
        }
    }
}
