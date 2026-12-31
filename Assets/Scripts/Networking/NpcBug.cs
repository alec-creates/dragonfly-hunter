using System;
using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// An NPC bug in the shared marsh: its network identity, its combat body (<see cref="BugVitals"/>), the dust and hazard
    /// effects on it, and the movement tuning on its prefab. Where the world is decided (offline, or on the host) its
    /// <see cref="NpcAiDriver"/> runs the <see cref="NpcAiBrain"/>, moves it and resolves its bites through
    /// <see cref="MarshStrikes"/> with the Core <see cref="PvpStrikeRules"/>, the same call a player's bite makes. Clients
    /// run none of that and only show the host's synced transform. An eaten NPC is removed; a bitten player hears about it
    /// through its own combat body. Prey a player may eat (a moth, for a dragonfly) also carries a <see cref="FlyPrey"/>
    /// with custom movement, so the dragonfly's catch basket eats it like any fly. Hazard plants hold and slow it through
    /// <see cref="Hazards"/> (set by <see cref="MarshHazards"/>). Others see it through <see cref="MarshSight"/>, with the
    /// stillness its driver tracks. One that is killed drops a <see cref="BugCorpse"/> on every machine, except a moth a
    /// dragonfly or a bird carries off.
    /// </summary>
    public class NpcBug : NetworkBehaviour, IMarshBug, ICombatBug, IDustable, ISightFactors
    {
        [SerializeField] private SpeciesId species = SpeciesId.Dragonfly;
        [Tooltip("Flyers keep to a cruising height inside the area; walkers stay on its floor.")]
        [SerializeField] private bool flies = true;
        [Tooltip("Top speed while fleeing, as a multiple of the species patrol speed (reached at full urgency).")]
        [SerializeField] private float fleeSpeedScale = 2f;
        [Tooltip("Top speed while hunting or evicting, as a multiple of the species patrol speed (reached at full urgency).")]
        [SerializeField] private float chaseSpeedScale = 1.6f;
        [Tooltip("How fast the bug turns toward the brain's direction.")]
        [SerializeField] private float steering = 4f;
        [Tooltip("Seconds between dragonfly strikes, so a miss is not retried every frame.")]
        [SerializeField] private float strikeCooldown = 0.8f;
        [Tooltip("Seconds an NPC dragonfly keeps after a dragonfly that bit it.")]
        [SerializeField] private float grudgeSeconds = 8f;
        [Tooltip("Distance, in metres, at which a grudge-holding dragonfly tries to bite back.")]
        [SerializeField] private float grudgeBiteRange = 3f;

        private FlyPrey asPrey;
        private NpcAiDriver driver;
        private bool registered;
        private PartBuild build;
        private bool dead;
        private readonly BugVitals vitals = new BugVitals();
        private readonly DustExposure dusted = new DustExposure();
        // On a client, where nothing says how fast the bug was going when it is taken away.
        private readonly BodyMotion watched = new BodyMotion();
        private Transform model;
        // How close to a vanished moth its catcher must be, with what the network lags behind: a dash covers 3.5 metres in that time.
        private const float CarriedOffRange = 8f;

        /// <summary>Holds and slows from hazard plants, decided and ticked where the world is decided.</summary>
        public HazardStatus Hazards { get; } = new HazardStatus();

        /// <summary>Deep in a moth's dust: it has lost sight of its target and does not strike.</summary>
        public bool Blinded => dusted.Strength > 0.5f;

        /// <summary>Speed multiplier from a moth's dust on it right now.</summary>
        public float DustSpeedScale => DustExposure.SpeedScale(dusted.Strength, SpeciesCombatProfile.For(SpeciesId.Moth).DustSlow);

        /// <summary>Raised on the deciding machine when this NPC is caught or removed.</summary>
        public event Action<NpcBug> Removed;

        public Transform Body => transform;
        public SpeciesId Species => species;
        public PartBuild Build => build ??= PartsEvolutionService.DefaultBuild(species);
        public bool Flies => flies;
        public float FleeSpeedScale => fleeSpeedScale;
        public float ChaseSpeedScale => chaseSpeedScale;
        public float Steering => steering;
        public float StrikeCooldown => strikeCooldown;
        public float GrudgeSeconds => grudgeSeconds;
        public float GrudgeBiteRange => grudgeBiteRange;
        public bool IsPlayerControlled => false;
        public int LineageId => 0;
        public bool IsHuntable => !dead && isActiveAndEnabled;
        public bool IsDead => dead;
        public Vector3 Velocity { get; private set; }
        public bool IsDashing => false;
        public bool StunsPredators => false;
        public IMarshBug Bug => this;
        public BugVitals Vitals => vitals;
        public NpcAiDriver Driver => driver;
        public VisibilityFactors SightFactors => driver != null ? driver.SightFactors : VisibilityFactors.Open;

        /// <summary>True on a client: the host moves this bug.</summary>
        public bool IsRemoteCopy => IsSpawned && !NetSession.HasWorldAuthority;

        /// <summary>
        /// Called by the spawner right after Instantiate, before it is spawned for clients. The brain is seeded so the same
        /// spawn order replays the same choices; the area's centre is the brain's home and its height the band it flies in, and it
        /// never leaves <paramref name="bounds"/> (world X/Z).
        /// A walker stays out of the ponds of <paramref name="layout"/> (null without a generated marsh).
        /// <paramref name="profile"/> may be null: the driver then uses its own profile, or the code defaults.
        /// </summary>
        public void Begin(NpcAiProfile profile, int seed, Vector3 centre, Vector3 halfSize, Rect bounds, MarshLayout layout)
        {
            // NPC backfill is unaffiliated (lineage 0) and hatches like any bug, spawn protection included.
            vitals.Hatch(MarshStrikes.IdOf(transform), 0, species, LifeStageId.Adult, false);
            driver.Begin(this, profile, seed, centre, halfSize, bounds, layout);
        }

        private void Awake()
        {
            asPrey = GetComponent<FlyPrey>();
            model = transform.Find("Model");
            // Prefabs built before the driver existed get one here; it only runs where the world is decided.
            driver = GetComponent<NpcAiDriver>();
            if (driver == null) driver = gameObject.AddComponent<NpcAiDriver>();
            // NPC dragonflies whirr like the players' (moths and mantises are near silent).
            if (species == SpeciesId.Dragonfly) WingBuzz.Ensure(gameObject);
        }

        private void Start()
        {
            SpeciesLook.Ensure(gameObject).Dress(species);
            if (species == SpeciesId.Moth) RigAnimator.Ensure<MothFlutter>(gameObject, transform);
            if (species == SpeciesId.Dragonfly) DragonflyAnimator.Ensure(gameObject);
            // Offline there is no network spawn; the deciding machine lists the bug here instead.
            if (!IsSpawned && NetSession.HasWorldAuthority) Register();
        }

        public override void OnNetworkSpawn()
        {
            if (IsServer) Register();
        }

        public override void OnNetworkDespawn()
        {
            Unregister();
            // The host knows how it went and drops its own (OnStruck). A client only sees the bug go. The spawner holds a
            // cull back while a player is close enough to see a corpse (MarshNpcSpawner), so one close by was killed.
            if (!IsServer && !WasCarriedOff()) BugCorpse.Drop(model, watched.Velocity);
        }

        private void LateUpdate()
        {
            if (IsRemoteCopy) watched.Sample(transform.position, transform.eulerAngles.y, Time.deltaTime);
        }

        /// <summary>Client: a moth that vanished right by a dragonfly or a bird went with it. Searches the scene, so only once a death.</summary>
        private bool WasCarriedOff()
        {
            if (species != SpeciesId.Moth) return false;
            if (AnyClose(FindObjectsByType<DragonflyController>()) || AnyClose(FindObjectsByType<BirdPredator>())) return true;
            NpcBug[] npcs = FindObjectsByType<NpcBug>();
            for (int i = 0; i < npcs.Length; i++)
                if (npcs[i].species == SpeciesId.Dragonfly && IsClose(npcs[i])) return true;
            return false;
        }

        private bool AnyClose(Component[] others)
        {
            for (int i = 0; i < others.Length; i++)
                if (IsClose(others[i])) return true;
            return false;
        }

        private bool IsClose(Component other) =>
            (other.transform.position - transform.position).sqrMagnitude <= CarriedOffRange * CarriedOffRange;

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

        /// <summary>Removes this NPC without a trace: carried off by a bird, or culled by the ecosystem plan.</summary>
        public void Remove()
        {
            if (dead) return;
            dead = true;
            Removed?.Invoke(this);
            NetSession.Remove(gameObject);
        }

        /// <summary>Deciding machine only: advances the dust and hazard timers on this bug.</summary>
        public void TickEffects(float deltaTime)
        {
            dusted.Tick(deltaTime);
            Hazards.Tick(deltaTime);
        }

        /// <summary>Inside a moth's Dust Burst this frame (host or offline).</summary>
        public void Dust(float lingerSeconds) => dusted.Expose(lingerSeconds);

        public void OnStruck(in BugStrikeResult result, ICombatBug attacker)
        {
            if (result.Eaten)
            {
                bool carriedOff = species == SpeciesId.Moth && attacker != null && attacker.Vitals.State.Species == SpeciesId.Dragonfly;
                if (!dead && carriedOff) DragonflyAnimator.ShowCatch(attacker.Bug?.Body);
                else if (!dead) BugCorpse.Drop(model, Velocity);
                Remove();
                return;
            }
            // Cannibal rules: a dragonfly bitten by a dragonfly fights back.
            if (species == SpeciesId.Dragonfly && attacker != null && attacker.Vitals.State.Species == SpeciesId.Dragonfly)
                driver.HoldGrudge(attacker);
        }

        public void OnBiteResolved(in BugStrikeResult result, ICombatBug target)
        {
            // An eaten target removes itself; the driver only needs to know the meal landed.
            if (result.Eaten) driver.Fed();
        }

        /// <summary>Deciding machine only: a shove (a dash hit's knockback). Steering eases it back out over a moment.</summary>
        public void Knock(Vector3 push)
        {
            if (dead) return;
            SetVelocity(Velocity + push);
        }

        /// <summary>Deciding machine only: the velocity the driver moved the body at this frame.</summary>
        public void SetVelocity(Vector3 velocity)
        {
            Velocity = velocity;
            if (asPrey != null) asPrey.SetExternalVelocity(velocity);
        }
    }
}
