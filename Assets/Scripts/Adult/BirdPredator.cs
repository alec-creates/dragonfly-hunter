using System.Collections.Generic;
using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// A bird that visits the marsh: it flies in from past the edge, circles over a flying player for a while,
    /// warns (its shadow sweeps the ground and it calls, see <see cref="BirdWarningCue"/>), then dives at them.
    /// The dive aims at where the dragonfly is going, but the bird can only turn so fast,
    /// so a well-timed dart to the side makes it miss. After its dives it flies off and the
    /// <see cref="BirdSpawner"/> removes it. A bird placed in a scene by hand (no spawner) instead circles where it
    /// stands forever and dives again after each rest, as birds used to.
    /// In a network session only the host runs the bird: it hunts the nearest in-play player, a
    /// NetworkTransform shows it to clients, and the threat and catch reach the hunted player
    /// alone, so one player's danger never shakes the other player's screen. Each player's own
    /// state decides whether it can be hunted, whether its Molt Husk stuns the bird, and the
    /// velocity the dive leads it by.
    /// Birds also take a moth now and then (<see cref="BirdPreyChoice"/>): an NPC moth or a player's moth, but only one in
    /// plain sight and clearly closer than any dragonfly. How far the bird spots its target is scaled by
    /// <see cref="MarshSight"/> (rain, cover, parts, stillness), and a target that slips into a hiding plant (a moth in a
    /// Broad Fern) is lost even mid-dive. A caught NPC moth is eaten; a caught player dies as before.
    /// A spawned bird hunts harder in the dark (<see cref="BirdSpawner.ThreatLevel"/>, <see cref="NightThreatRules"/>):
    /// after sunset it spots prey from further, circles less, warns for less time, dives faster, tracks darts more sharply
    /// and dives more often per visit, and it is calm again by sunrise. Only the Night of an extraction run goes further,
    /// until a dodge rarely saves you.
    /// </summary>
    public class BirdPredator : NetworkBehaviour
    {
        /// <summary>Where a bird is in its visit. Shared with clients so every player sees the same warning.</summary>
        public enum Phase : byte { Arriving, Circling, Warning, Diving, Recovering, Leaving }

        [Header("Circling")]
        [SerializeField] private float circleRadius = 14f;
        [SerializeField] private float circleHeight = 18f;
        [SerializeField] private float circleSpeed = 9f;
        [Tooltip("How fast the circle drifts after the player it is stalking, in metres per second.")]
        [SerializeField] private float circleFollowSpeed = 4f;

        [Header("Diving")]
        [SerializeField] private float detectRange = 24f;
        [SerializeField] private float diveSpeed = 19f;
        [Tooltip("How sharply the bird can correct its dive. Lower = easier to dodge.")]
        [SerializeField] private float diveTurnDegreesPerSecond = 70f;
        [SerializeField] private float maxDiveSeconds = 3f;
        [SerializeField] private float catchRadius = 1.1f;

        [Header("Recovery")]
        [SerializeField] private float recoverSpeed = 8f;
        [Tooltip("Rest between dives for a bird placed by hand. Spawned birds use their BirdPacing instead.")]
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
        private IMarshBug preyBug;
        // A moth target (NPC or player). Only one of prey and moth is set.
        private IMarshBug moth;
        private NetworkDragonfly preyNetwork;
        private GoalPond goal;
        private DragonflyCatcher clutchCatcher;
        private BirdSpawner spawner;
        private BirdPacing pacing;
        private Vector3 centre;
        private Vector3 velocity;
        private Vector3 exitPoint;
        private Phase state = Phase.Circling;
        private float angle;
        private float timer;
        private float patienceLeft;
        private float warningLength;
        private int divesLeft = int.MaxValue;
        private float threat;
        private bool hadSight;
        private bool visitStarted;

        // What clients need to show this bird's danger to the player it is hunting.
        private readonly NetworkVariable<float> sharedThreat = new NetworkVariable<float>();
        private readonly NetworkVariable<bool> sharedDiving = new NetworkVariable<bool>();
        private readonly NetworkVariable<ulong> sharedTarget = new NetworkVariable<ulong>(ulong.MaxValue);
        private readonly NetworkVariable<Phase> sharedPhase = new NetworkVariable<Phase>(Phase.Circling);

        /// <summary>Where this bird is in its visit, on every machine.</summary>
        public Phase CurrentPhase => IsSpawned && !IsServer ? sharedPhase.Value : state;

        /// <summary>Diving at this machine's player.</summary>
        public bool IsDiving
        {
            get
            {
                if (IsSpawned && !IsServer) return sharedDiving.Value && TargetsLocalClient;
                return state == Phase.Diving && PreyIsLocal;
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

        private bool PreyIsLocal
        {
            get
            {
                if (prey != null) return NetSession.IsLocallyOwned(prey);
                return MothAlive && moth.IsPlayerControlled && NetSession.IsLocallyOwned(moth.Body);
            }
        }

        /// <summary>A caught NPC moth is destroyed while the bird still holds it; a destroyed component has no body to read.</summary>
        private bool MothAlive => moth != null && !(moth is UnityEngine.Object unityObject && unityObject == null) && moth.Body != null;

        private bool HasTarget => prey != null || MothAlive;

        /// <summary>The hunted bug's body. Check <see cref="HasTarget"/> first.</summary>
        private Transform TargetBody => prey != null ? prey.transform : moth.Body;

        /// <summary>
        /// Spawner only, right after instantiating: fly in from here to circle over <paramref name="over"/>,
        /// stalking <paramref name="target"/>.
        /// </summary>
        public void BeginVisit(BirdSpawner owner, DragonflyController target, Vector3 over)
        {
            spawner = owner;
            pacing = owner != null ? owner.Pacing : null;
            centre = new Vector3(over.x, 0f, over.z);
            SetPrey(target);
            Vector3 flat = transform.position - centre;
            angle = Mathf.Atan2(flat.z, flat.x);
            divesLeft = pacing != null ? pacing.MaxDivesPerVisit + NightThreatRules.ExtraDives(ThreatLevel) : int.MaxValue;
            state = Phase.Arriving;
            visitStarted = true;
        }

        /// <summary>Spawner only: a visit drawn by a player moth (no dragonfly is flying). Same as the dragonfly overload otherwise.</summary>
        public void BeginVisit(BirdSpawner owner, IMarshBug mothTarget, Vector3 over)
        {
            BeginVisit(owner, (DragonflyController)null, over);
            SetMoth(mothTarget);
        }

        private void Start()
        {
            goal = FindAnyObjectByType<GoalPond>();
            if (visitStarted) return;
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

            if (state == Phase.Circling && (spawner != null || NetSession.IsActive)) PickTarget();

            float dt = Time.deltaTime;
            switch (state)
            {
                case Phase.Arriving: Arrive(dt); break;
                case Phase.Circling: Circle(dt); break;
                case Phase.Warning: Warn(dt); break;
                case Phase.Diving: Dive(dt); break;
                case Phase.Recovering: Recover(dt); break;
                case Phase.Leaving: Leave(dt); break;
            }

            if (velocity.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(velocity);
            PublishThreat();
            ShareThreat();
        }

        private void SetPrey(DragonflyController dragonfly)
        {
            if (dragonfly == prey && moth == null) return;
            prey = dragonfly;
            moth = null;
            preyBug = prey != null ? prey.GetComponent<IMarshBug>() : null;
            preyNetwork = prey != null ? prey.GetComponent<NetworkDragonfly>() : null;
            clutchCatcher = prey != null ? prey.GetComponent<DragonflyCatcher>() : null;
            hadSight = false;
        }

        private void SetMoth(IMarshBug target)
        {
            if (target == moth && prey == null) return;
            SetPrey(null);
            moth = target;
        }

        /// <summary>
        /// While circling: stalk the in-play player dragonfly closest to the bird, or a moth in plain sight that is clearly
        /// closer (<see cref="BirdPreyChoice"/>). Dead or busy players are skipped, and so is a player a bird dove at recently.
        /// </summary>
        private void PickTarget()
        {
            DragonflyController bestDragonfly = null;
            IMarshBug bestMoth = null;
            float bestRank = float.PositiveInfinity;
            float range = detectRange * DetectScale;
            IReadOnlyList<IMarshBug> all = MarshBugs.All;
            for (int i = 0; i < all.Count; i++)
            {
                IMarshBug bug = all[i];
                if (bug == null || !bug.IsHuntable || bug.Body == null) continue;
                float distance = (bug.Body.position - transform.position).magnitude;
                if (bug.Species == SpeciesId.Moth)
                {
                    float rank = BirdPreyChoice.Rank(SpeciesId.Moth, distance, MarshSight.Of(bug), range);
                    if (rank >= bestRank) continue;
                    bestRank = rank;
                    bestMoth = bug;
                    bestDragonfly = null;
                    continue;
                }

                // Threat feedback and catches of a dragonfly are routed to its player's client.
                if (!bug.IsPlayerControlled || !bug.Body.TryGetComponent(out DragonflyController dragonfly)) continue;
                if (spawner != null && spawner.IsCoolingDown(dragonfly)) continue;
                float dragonflyRank = PerchVulnerability.Rank(BirdPreyChoice.Rank(SpeciesId.Dragonfly, distance, 1f, range),
                    distance, range, MarshSight.PerchOf(bug));
                if (dragonflyRank >= bestRank) continue;
                bestRank = dragonflyRank;
                bestDragonfly = dragonfly;
                bestMoth = null;
            }

            if (bestMoth != null) SetMoth(bestMoth);
            else SetPrey(bestDragonfly);
        }

        private void ShareThreat()
        {
            if (!IsSpawned) return;
            sharedThreat.Value = threat;
            sharedDiving.Value = state == Phase.Diving;
            sharedPhase.Value = state;
            sharedTarget.Value = TryGetPreyClient(out ulong owner) ? owner : ulong.MaxValue;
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
            if (moth != null && !moth.IsPlayerControlled)
            {
                // An NPC moth is simply eaten; no player needs telling. CatchPrey only runs on a live target.
                if (moth is NpcBug npc) npc.Remove();
                SetPrey(null);
                return;
            }

            Vector3 victim = TargetBody.position;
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
            if (!IsSpawned || !HasTarget) return false;
            if (moth != null && !moth.IsPlayerControlled) return false;
            if (!TargetBody.TryGetComponent(out NetworkObject target)) return false;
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

        private void Arrive(float dt)
        {
            Vector3 target = CirclePoint();
            MoveTowards(target, pacing != null ? pacing.TravelSpeed : circleSpeed * 1.5f, dt);
            if ((target - transform.position).sqrMagnitude > 4f) return;
            state = Phase.Circling;
            timer = pacing != null ? pacing.PickHover() * NightThreatRules.HoverScale(ThreatLevel) : restSeconds;
            patienceLeft = Patience;
        }

        private void Circle(float dt)
        {
            FollowPrey(dt);
            angle += circleSpeed / circleRadius * dt;
            MoveTowards(CirclePoint(), circleSpeed * 1.5f, dt);

            // Extra flies past the egg quota shorten this circle immediately, not only on the next one.
            // A husk stun pauses the countdown so the bird cannot commit the instant the stun ends.
            if (!PredatorsStunned) timer -= dt * RestUrgency;
            if (timer > 0f) return;

            if (CanSeePrey())
            {
                state = Phase.Warning;
                warningLength = pacing != null ? pacing.WarningSeconds * NightThreatRules.WarningSecondsScale(ThreatLevel) : 0f;
                // A shimmer or eyespots (Iridescent Veins, Luna Eyespots) make the bird hesitate before it commits.
                timer = warningLength + PreyHesitation;
                return;
            }
            // Circled long enough and still nobody below: give up and go.
            patienceLeft -= dt;
            if (spawner != null && patienceLeft <= 0f) BeginLeaving();
        }

        /// <summary>Committed: the shadow and call give the player a moment before the dive.</summary>
        private void Warn(float dt)
        {
            angle += circleSpeed / circleRadius * dt;
            MoveTowards(CirclePoint(), circleSpeed, dt);
            if (!CanSeePrey())
            {
                // Lost them (hid, died, or a husk stun): back to circling for a short while.
                state = Phase.Circling;
                timer = ShortHover;
                return;
            }
            timer -= dt;
            if (timer > 0f) return;

            state = Phase.Diving;
            timer = maxDiveSeconds;
            velocity = (TargetBody.position - transform.position).normalized * ScaledDiveSpeed;
            divesLeft--;
            if (spawner != null && prey != null) spawner.NoteAttack(prey.transform);
            else if (spawner != null && MothAlive && moth.IsPlayerControlled) spawner.NoteAttack(moth.Body);
            // PublishThreat sees the dive and will not also emit a lock on this frame.
            RaiseBeat(ThreatBeat.PredatorDive);
        }

        /// <summary>The circle drifts after the stalked player, so a short circle still ends over them.</summary>
        private void FollowPrey(float dt)
        {
            if (spawner == null || !HasTarget || PreyOffLimits()) return;
            Vector3 goalCentre = spawner.ClampToArena(TargetBody.position);
            centre = Vector3.MoveTowards(centre, goalCentre, circleFollowSpeed * dt);
        }

        private void BeginLeaving()
        {
            state = Phase.Leaving;
            exitPoint = spawner != null ? spawner.OffstagePoint(transform.position) : transform.position;
        }

        private void Leave(float dt)
        {
            MoveTowards(exitPoint, pacing != null ? pacing.TravelSpeed : recoverSpeed, dt);
            if ((exitPoint - transform.position).sqrMagnitude > 1f) return;
            if (spawner != null) spawner.Release(this);
        }

        private void Dive(float dt)
        {
            // Slipping into a hiding plant mid-dive throws the bird off.
            if (!HasTarget || PreyOffLimits() || PredatorsStunned || TargetHidden)
            {
                state = Phase.Recovering;
                return;
            }

            float speed = ScaledDiveSpeed;
            Vector3 aim = InterceptAssist.PredictIntercept(transform.position, speed, TargetBody.position, PreyVelocity);
            Vector3 desired = (aim - transform.position).normalized * speed;
            float turn = diveTurnDegreesPerSecond * NightThreatRules.TurnRateScale(ThreatLevel);
            velocity = Vector3.RotateTowards(velocity, desired, turn * Mathf.Deg2Rad * dt, 0f);
            transform.position += velocity * dt;

            Vector3 toPrey = TargetBody.position - transform.position;
            if (toPrey.magnitude <= catchRadius)
            {
                CatchPrey();
                state = Phase.Recovering;
                return;
            }

            // Give up when the dive runs long, nears the water, or has clearly overshot.
            timer -= dt;
            bool overshot = Vector3.Dot(velocity, toPrey) < 0f && toPrey.magnitude > 3f;
            if (timer <= 0f || transform.position.y < 0.8f || overshot) state = Phase.Recovering;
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
            if ((target - transform.position).sqrMagnitude >= 1f) return;
            if (spawner != null && divesLeft <= 0)
            {
                BeginLeaving();
                return;
            }
            state = Phase.Circling;
            timer = ShortHover;
            patienceLeft = Patience;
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

            if (state == Phase.Diving && HasTarget && !PreyOffLimits())
            {
                hadSight = false;
                float range = detectRange * DetectScale * PreyCamouflage;
                float span = range - catchRadius;
                float dist = (TargetBody.position - transform.position).magnitude;
                float closeness = span > 0.01f ? 1f - Mathf.Clamp01((dist - catchRadius) / span) : 1f;
                threat = Mathf.Clamp01(Mathf.Max(Mathf.Lerp(diveThreatFloor, 1f, closeness), clutch));
                return;
            }

            if ((state == Phase.Circling || state == Phase.Warning) && CanSeePrey())
            {
                // The warning ramps the danger from the lock level up to where the dive starts.
                float warned = state == Phase.Warning && warningLength > 0f
                    ? Mathf.Lerp(lockThreat, diveThreatFloor, 1f - Mathf.Clamp01(timer / warningLength))
                    : lockThreat;
                threat = Mathf.Clamp01(Mathf.Max(warned, clutch));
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
            if (!HasTarget || PreyOffLimits()) return false;
            Vector3 to = TargetBody.position - transform.position;
            if (PredatorsStunned) return false;
            return to.magnitude <= detectRange * DetectScale * PreyCamouflage
                && TargetBody.position.y < transform.position.y - 1f;
        }

        private bool TargetHidden => prey != null ? HazardCover.IsConcealed(preyBug) : MothAlive && HazardCover.IsConcealed(moth);

        private bool PreyIsNetworked => preyNetwork != null && preyNetwork.IsSpawned;

        /// <summary>
        /// Death, an evolution screen, or a menu puts the prey out of reach: its owner's state online, this machine's
        /// offline. Offline, a dragonfly that is switched off (still a nymph in the live marsh) is out of reach too.
        /// </summary>
        private bool PreyOffLimits()
        {
            if (moth != null) return !MothAlive || !moth.IsHuntable;
            return PreyIsNetworked ? !preyNetwork.IsHuntable : GameSession.GameplayPaused || !prey.isActiveAndEnabled;
        }

        /// <summary>The hunted player's Molt Husk burst stuns this bird; another player's burst does not.</summary>
        private bool PredatorsStunned
        {
            get
            {
                if (moth != null) return MothAlive && moth.StunsPredators;
                if (PreyIsNetworked) return preyNetwork.StunsPredators;
                return RunState.Instance != null && RunState.Instance.PredatorsStunned;
            }
        }

        /// <summary>
        /// Multiplier on the bird's spotting range for its target, through <see cref="MarshSight"/> (rain, cover,
        /// stillness), and wider for a perched dragonfly (<see cref="PerchVulnerability"/>). A dragonfly's parts
        /// term is its player's own bird camouflage (mutations and part visibility), not the host's; a moth's comes from the
        /// build it wears.
        /// </summary>
        private float PreyCamouflage
        {
            get
            {
                if (moth != null) return MothAlive ? MarshSight.Of(moth) : 1f;
                PerchExposure perch = MarshSight.PerchOf(preyBug);
                float camouflage = PreyIsNetworked ? preyNetwork.BirdDetectScale : LocalInstincts.BirdSpotScale(perch != PerchExposure.None);
                float seen = preyBug != null ? MarshSight.Of(preyBug, camouflage) : camouflage * MarshSight.RainMultiplier;
                return seen * PerchVulnerability.DetectScale(perch);
            }
        }

        /// <summary>Seconds the prey's parts make this bird hesitate before a dive: the host has every player's build.</summary>
        private float PreyHesitation
        {
            get
            {
                PartBuild build;
                if (moth != null) build = moth.Build;
                else build = PreyIsNetworked ? preyNetwork.Build : GameSession.Exists ? GameSession.Instance.LocalBuild : null;
                return build != null ? build.AbilitySeconds(PartAbility.BirdHesitation) : 0f;
            }
        }

        /// <summary>A puppet's kinematic body reports no velocity, so networked players use the owner's shared one.</summary>
        private Vector3 PreyVelocity
        {
            get
            {
                if (moth != null) return MothAlive ? moth.Velocity : Vector3.zero;
                return PreyIsNetworked ? preyNetwork.Velocity : prey.Velocity;
            }
        }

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

        private float DetectScale =>
            (1f + Mathf.Min(maxDetectBonus, ExtraFlies * detectBonusPerExtraFly)) * NightThreatRules.DetectRangeScale(ThreatLevel);

        private float ScaledDiveSpeed =>
            diveSpeed * (1f + Mathf.Min(maxDiveSpeedBonus, ExtraFlies * diveSpeedBonusPerExtraFly)) * NightThreatRules.DiveSpeedScale(ThreatLevel);

        /// <summary>How hard the time of day makes birds hunt, through the spawner's day cycle. A hand-placed bird hunts as by day.</summary>
        private float ThreatLevel => spawner != null ? spawner.ThreatLevel : 0f;

        private float ShortHover => pacing != null ? pacing.PickShortHover() * NightThreatRules.HoverScale(ThreatLevel) : restSeconds;

        private float Patience => pacing != null ? pacing.PatienceSeconds * NightThreatRules.PatienceScale(ThreatLevel) : float.MaxValue;

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.red;
            Gizmos.DrawWireSphere(transform.position, detectRange);
        }
    }
}
