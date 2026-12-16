using System;
using System.Runtime.CompilerServices;
using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// An NPC bug in the shared marsh. Where the world is decided (offline, or on the host) it senses nearby bugs
    /// from <see cref="MarshBugs"/>, ticks its own <see cref="NpcBrain"/>, and turns the decision into movement
    /// inside its habitat area. A strike is a bite resolved by <see cref="MarshStrikes"/> with the Core
    /// <see cref="PvpStrikeRules"/>, the same call a player's bite makes: vitality, dodges, slips and the kill all come
    /// from there, and a mantis still needs its <see cref="MantisAmbushTracker"/> charge. An eaten NPC is removed; a
    /// bitten player hears about it through its own combat body. An NPC dragonfly bitten by another dragonfly turns on
    /// it for a while, and an adult NPC dragonfly also starts its own cannibal hunt on a clearly weaker dragonfly (or an
    /// equal when hungry): each row carries the other bug's combat profile (stage, instar, vitality, hatch protection)
    /// and the brain gets <see cref="MarshStrikes.Combat"/>, so <see cref="PvpStrikeRules"/> family and protection gates apply. Clients
    /// run none of this and only show the host's synced transform. Prey a player may eat (a moth, for a dragonfly) also carries a
    /// <see cref="FlyPrey"/> with custom movement, so the dragonfly's catch basket eats it like any fly.
    /// Hazard plants hold and slow it through <see cref="Hazards"/> (set by <see cref="MarshHazards"/>), and it does not
    /// sense a bug hiding in cover (<see cref="HazardCover"/>: a moth in a Broad Fern).
    /// </summary>
    public class NpcBug : NetworkBehaviour, IMarshBug, ICombatBug, IDustable
    {
        private const int MaxNearby = 24;
        private const float SenseRadius = 16f;

        [SerializeField] private SpeciesId species = SpeciesId.Dragonfly;
        [Tooltip("Flyers keep to a cruising height inside the area; walkers stay on its floor.")]
        [SerializeField] private bool flies = true;
        [Tooltip("Speed multiplier while fleeing, on top of the species patrol speed and the urgency.")]
        [SerializeField] private float fleeSpeedScale = 2f;
        [Tooltip("Speed multiplier while chasing prey.")]
        [SerializeField] private float chaseSpeedScale = 1.6f;
        [Tooltip("How fast the bug turns toward the brain's direction.")]
        [SerializeField] private float steering = 4f;
        [Tooltip("Seconds between dragonfly strikes, so a miss is not retried every frame.")]
        [SerializeField] private float strikeCooldown = 0.8f;
        [Tooltip("Seconds an NPC dragonfly keeps after a dragonfly that bit it.")]
        [SerializeField] private float grudgeSeconds = 8f;
        [Tooltip("Distance, in metres, at which a grudge-holding dragonfly tries to bite back.")]
        [SerializeField] private float grudgeBiteRange = 3f;

        private readonly NearbyBugSnapshot[] nearby = new NearbyBugSnapshot[MaxNearby];
        private readonly IMarshBug[] nearbyBugs = new IMarshBug[MaxNearby];

        private NpcBrain brain;
        private NpcSpeciesProfile profile;
        private MantisAmbushTracker mantis;
        private FlyPrey asPrey;
        private Vector3 areaCentre;
        private Vector3 areaHalfSize = new Vector3(10f, 2f, 10f);
        private float cruiseHeight;
        private float strikeReady;
        private bool registered;
        private bool dead;
        private readonly BugVitals vitals = new BugVitals();
        private ICombatBug rival;
        private float rivalUntil;
        private SeededNpcRandom rivalRandom;
        private readonly DustExposure dusted = new DustExposure();

        /// <summary>Holds and slows from hazard plants, decided and ticked where the world is decided.</summary>
        public HazardStatus Hazards { get; } = new HazardStatus();

        /// <summary>Deep in a moth's dust: it has lost sight of its target and does not strike.</summary>
        private bool Blinded => dusted.Strength > 0.5f;

        /// <summary>Raised on the deciding machine when this NPC is caught or removed.</summary>
        public event Action<NpcBug> Removed;

        public Transform Body => transform;
        public SpeciesId Species => species;
        public bool IsPlayerControlled => false;
        public int LineageId => 0;
        public bool IsHuntable => !dead && isActiveAndEnabled;
        public Vector3 Velocity { get; private set; }
        public bool IsDashing => false;
        public bool StunsPredators => false;
        public IMarshBug Bug => this;
        public BugVitals Vitals => vitals;

        /// <summary>What the brain is doing, for tests and the Inspector.</summary>
        public NpcDecision LastDecision { get; private set; }

        /// <summary>True on a client: the host moves this bug.</summary>
        private bool IsRemoteCopy => IsSpawned && !NetSession.HasWorldAuthority;

        /// <summary>
        /// Called by the spawner right after Instantiate, before it is spawned for clients. The brain is seeded
        /// so the same spawn order replays the same choices; the area is the habitat box it lives in.
        /// </summary>
        public void Begin(NpcDecisionConfig config, int seed, Vector3 centre, Vector3 halfSize)
        {
            areaCentre = centre;
            areaHalfSize = halfSize;
            profile = NpcSpeciesProfile.Get(species);
            // The combat config turns on the brain's cannibal hunt (adult self + rival rows with a combat profile).
            brain = new NpcBrain(species, config, new SeededNpcRandom(seed), MarshStrikes.Combat);
            rivalRandom = new SeededNpcRandom(seed ^ 0x51f2c0e3);
            mantis = species == SpeciesId.PrayingMantis ? new MantisAmbushTracker() : null;
            var heightRandom = new SeededNpcRandom(seed ^ 0x5bd1e995);
            cruiseHeight = Mathf.Lerp(-0.4f, 0.6f, heightRandom.NextUnitFloat()) * areaHalfSize.y;
            // NPC backfill is unaffiliated (lineage 0) and hatches like any bug, spawn protection included.
            vitals.Hatch(MarshStrikes.IdOf(transform), 0, species, LifeStageId.Adult, false);
        }

        private void Awake()
        {
            asPrey = GetComponent<FlyPrey>();
            // NPC dragonflies whirr like the players' (moths and mantises are near silent).
            if (species == SpeciesId.Dragonfly) WingBuzz.Ensure(gameObject);
        }

        private void Start()
        {
            // Offline there is no network spawn; the deciding machine lists the bug here instead.
            if (!IsSpawned && NetSession.HasWorldAuthority) Register();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) Register();
        }

        public override void OnNetworkDespawn() => Unregister();

        public override void OnDestroy()
        {
            Unregister();
            base.OnDestroy();
        }

        private void Register()
        {
            if (registered) return;
            registered = true;
            MarshBugs.Register(this);
        }

        private void Unregister()
        {
            if (!registered) return;
            registered = false;
            MarshBugs.Unregister(this);
            if (!dead)
            {
                dead = true;
                Removed?.Invoke(this);
            }
        }

        /// <summary>Removes this NPC: caught by a predator, or culled by the ecosystem plan.</summary>
        public void Remove()
        {
            if (dead) return;
            dead = true;
            Removed?.Invoke(this);
            NetSession.Remove(gameObject);
        }

        private void Update()
        {
            if (IsRemoteCopy || brain == null || dead) return;

            float dt = Time.deltaTime;
            dusted.Tick(dt);
            Hazards.Tick(dt);
            if (!NetSession.IsActive && GameSession.GameplayPaused)
            {
                SetVelocity(Vector3.zero);
                return;
            }

            int count = Sense();
            BugCombatant body = vitals.State;
            // NPCs have no stomach yet: NaN counts as sated, so only a clearly weaker rival is hunted.
            var self = new NpcSelfState(SelfId, 0, species, true,
                mantis != null && mantis.IsLungeReady, false, 0f, 0f, 0f,
                body.Stage, body.Instar, body.SpawnProtectionRemaining, float.NaN);
            NpcDecision decision = brain.Tick(dt, self, new ReadOnlySpan<NearbyBugSnapshot>(nearby, 0, count),
                rivalRandom.NextUnitFloat());
            LastDecision = decision;

            Vector3 direction = new Vector3(decision.Direction.X, decision.Direction.Y, decision.Direction.Z);
            float speed = 0f;
            switch (decision.Intent)
            {
                case NpcIntent.Wander:
                case NpcIntent.Forage:
                    speed = profile.PatrolSpeed;
                    break;
                case NpcIntent.Approach:
                    speed = profile.PatrolSpeed * Mathf.Lerp(1f, chaseSpeedScale, decision.Urgency);
                    break;
                case NpcIntent.Flee:
                    speed = profile.PatrolSpeed * Mathf.Lerp(1.2f, fleeSpeedScale, decision.Urgency);
                    break;
                case NpcIntent.Strike:
                    speed = species == SpeciesId.PrayingMantis ? 0f : profile.PatrolSpeed * chaseSpeedScale;
                    TryStrike(decision, count);
                    break;
            }
            vitals.Tick(dt, decision.Intent == NpcIntent.Flee, false);
            if (FollowGrudge(ref direction)) speed = profile.PatrolSpeed * chaseSpeedScale;

            speed *= DustExposure.SpeedScale(dusted.Strength, SpeciesCombatProfile.For(SpeciesId.Moth).DustSlow);
            speed *= Hazards.SpeedScale;
            Vector3 desired = direction.sqrMagnitude > 0.0001f ? direction.normalized * speed : Vector3.zero;
            desired = KeepInArea(desired);
            if (Hazards.IsHeld) desired = Vector3.zero;
            Vector3 velocity = Vector3.Lerp(Velocity, desired, 1f - Mathf.Exp(-steering * dt));
            mantis?.Tick(dt, velocity.magnitude);
            Move(velocity, dt);
        }

        // Identity hash: a stable int per object for this session, no allocation, and the same id every NPC sees.
        private int SelfId => RuntimeHelpers.GetHashCode(transform);

        private static int IdOf(IMarshBug bug) => RuntimeHelpers.GetHashCode(bug.Body);

        /// <summary>Fills the reused snapshot buffer from the marsh's bug list: every live bug within sensing range.</summary>
        private int Sense()
        {
            int count = 0;
            Vector3 here = transform.position;
            var bugs = MarshBugs.All;
            for (int i = 0; i < bugs.Count && count < MaxNearby; i++)
            {
                IMarshBug other = bugs[i];
                if (ReferenceEquals(other, this) || other == null || other.Body == null) continue;
                // A bug hiding in cover is invisible to NPC senses, hunters and prey alike.
                if (HazardCover.IsConcealed(other)) continue;
                Vector3 toOther = other.Body.position - here;
                float distance = toOther.magnitude;
                if (distance > SenseRadius) continue;
                Vector3 toward = distance > 0.0001f ? toOther / distance : Vector3.zero;
                float closing = distance > 0.0001f ? Vector3.Dot(Velocity - other.Velocity, toward) : 0f;
                bool ambushReady = other is NpcBug npc && npc.mantis != null && npc.mantis.IsAmbushReady;
                // The real lineage: one id for all of a player's bugs, 0 for NPC backfill, so family immunity can trip.
                // A hatched combat body makes the row a possible rival; anything else keeps NaN vitality (food chain only).
                ICombatBug combat = other as ICombatBug ?? other.Body.GetComponent<ICombatBug>();
                if (combat != null && combat.Vitals != null && combat.Vitals.Hatched)
                {
                    BugCombatant b = combat.Vitals.State;
                    nearby[count] = new NearbyBugSnapshot(IdOf(other), other.LineageId, other.Species, distance, closing,
                        other.IsPlayerControlled, other.IsHuntable, ambushReady, toward.x, toward.y, toward.z,
                        b.Stage, b.Instar, b.Vitality, b.SpawnProtectionRemaining);
                }
                else
                {
                    nearby[count] = new NearbyBugSnapshot(IdOf(other), other.LineageId, other.Species, distance, closing,
                        other.IsPlayerControlled, other.IsHuntable, ambushReady, toward.x, toward.y, toward.z);
                }
                nearbyBugs[count] = other;
                count++;
            }
            for (int i = count; i < MaxNearby; i++) nearbyBugs[i] = null;
            return count;
        }

        /// <summary>Inside a moth's Dust Burst this frame (host or offline).</summary>
        public void Dust(float lingerSeconds) => dusted.Expose(lingerSeconds);

        private void TryStrike(in NpcDecision decision, int count)
        {
            if (!decision.HasTarget || Blinded) return;
            IMarshBug target = null;
            float distance = 0f;
            for (int i = 0; i < count; i++)
            {
                if (nearby[i].Id != decision.TargetId) continue;
                target = nearbyBugs[i];
                distance = nearby[i].Distance;
                break;
            }
            if (target == null || !target.IsHuntable || target.StunsPredators) return;
            ICombatBug defender = target as ICombatBug ?? target.Body.GetComponent<ICombatBug>();
            if (defender == null) return;

            if (species == SpeciesId.PrayingMantis)
            {
                // The tracker owns the camouflage charge and the lunge cooldown; the bite reads both from it.
                vitals.Set(vitals.State.WithAmbushReady(mantis.IsAmbushReady).WithStrikeCooldown(mantis.LungeCooldownRemaining));
                BugStrikeResult result = MarshStrikes.Strike(this, defender);
                // A committed swing is a lunge: the ambush milestone and the charge reset still happen.
                if (result.Committed) mantis.TryLunge(distance);
                return;
            }

            if (Time.time < strikeReady) return;
            strikeReady = Time.time + strikeCooldown;
            MarshStrikes.Strike(this, defender);
        }

        /// <summary>
        /// An NPC dragonfly that a dragonfly bit chases it and bites back while the grudge lasts. True while it does,
        /// with <paramref name="direction"/> pointed at the rival.
        /// </summary>
        private bool FollowGrudge(ref Vector3 direction)
        {
            if (rival == null) return false;
            if (Time.time > rivalUntil || !IsAlive(rival) || !rival.Bug.IsHuntable || !rival.Vitals.IsAlive)
            {
                rival = null;
                return false;
            }

            Vector3 toRival = rival.Bug.Body.position - transform.position;
            direction = toRival;
            if (toRival.magnitude <= grudgeBiteRange && Time.time >= strikeReady && !Blinded)
            {
                strikeReady = Time.time + strikeCooldown;
                MarshStrikes.Strike(this, rival);
            }
            return true;
        }

        private static bool IsAlive(ICombatBug bug) => bug is UnityEngine.Object unityObject ? unityObject != null : bug != null;

        public void OnStruck(in BugStrikeResult result, ICombatBug attacker)
        {
            if (result.Eaten)
            {
                Remove();
                return;
            }
            // Cannibal rules: a dragonfly bitten by a dragonfly fights back.
            if (species == SpeciesId.Dragonfly && attacker != null && attacker.Vitals.State.Species == SpeciesId.Dragonfly)
            {
                rival = attacker;
                rivalUntil = Time.time + grudgeSeconds;
            }
        }

        public void OnBiteResolved(in BugStrikeResult result, ICombatBug target)
        {
            // An eaten target removes itself; a hit leaves the brain to decide what comes next.
        }

        /// <summary>Soft walls: past the area's edge the bug turns back in. Flyers drift toward their cruising height.</summary>
        private Vector3 KeepInArea(Vector3 desired)
        {
            Vector3 offset = transform.position - areaCentre;
            Vector3 push = Vector3.zero;
            if (offset.x > areaHalfSize.x) push.x = -1f;
            else if (offset.x < -areaHalfSize.x) push.x = 1f;
            if (offset.z > areaHalfSize.z) push.z = -1f;
            else if (offset.z < -areaHalfSize.z) push.z = 1f;

            float speed = Mathf.Max(desired.magnitude, profile.PatrolSpeed * 0.5f);
            if (push.sqrMagnitude > 0f) desired = Vector3.Lerp(desired, push.normalized * speed, 0.75f);

            if (flies)
            {
                float heightError = cruiseHeight - offset.y;
                desired.y += Mathf.Clamp(heightError, -1f, 1f) * profile.PatrolSpeed * 0.5f;
            }
            else
            {
                desired.y = 0f;
            }
            return desired;
        }

        private void Move(Vector3 velocity, float dt)
        {
            Vector3 position = transform.position + velocity * dt;
            float floor = areaCentre.y - areaHalfSize.y;
            float ceiling = areaCentre.y + areaHalfSize.y;
            position.y = flies ? Mathf.Clamp(position.y, floor, ceiling) : floor;
            transform.position = position;

            Vector3 flat = new Vector3(velocity.x, 0f, velocity.z);
            if (flat.sqrMagnitude > 0.04f) transform.rotation = Quaternion.LookRotation(flat);
            SetVelocity(velocity);
        }

        /// <summary>Deciding machine only: a shove (a dash hit's knockback). Steering eases it back out over a moment.</summary>
        public void Knock(Vector3 push)
        {
            if (dead) return;
            SetVelocity(Velocity + push);
        }

        private void SetVelocity(Vector3 velocity)
        {
            Velocity = velocity;
            if (asPrey != null) asPrey.SetExternalVelocity(velocity);
        }
    }
}
