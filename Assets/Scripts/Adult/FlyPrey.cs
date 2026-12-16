using System;
using System.Collections.Generic;
using DragonflyHunter.Core;
using DragonflyHunter.Networking;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Adult
{
    /// <summary>
    /// A fly that buzzes between random points in a box, changing direction often,
    /// and jinks sideways when the dragonfly gets close. Its velocity is public so the
    /// lead indicator can predict where it will be.
    /// In a network session the host moves every fly and it jinks away from whichever player is
    /// closest; clients only display it (a NetworkTransform carries the motion), work out its velocity
    /// from that motion, and ask the host to remove a fly they catch.
    /// A new fly grows in from nothing on every machine instead of popping into view. Hazard plants can hold a fly
    /// (a sundew) or eat it (a snap trap) where the world is decided.
    /// </summary>
    public class FlyPrey : NetworkBehaviour, ICatchablePrey
    {
        [Header("Reward")]
        [SerializeField] private int evolutionPoints = 5;

        [Header("Flight")]
        [SerializeField] private float speed = 5.5f;
        [SerializeField] private float turnRate = 6f;
        [SerializeField] private float minLegTime = 0.6f;
        [SerializeField] private float maxLegTime = 1.8f;
        [SerializeField] private Vector3 areaCentre = new Vector3(0f, 4f, 0f);
        [SerializeField] private Vector3 areaHalfSize = new Vector3(30f, 3.5f, 30f);

        [Header("Evasion")]
        [SerializeField] private float panicRadius = 3.5f;
        [SerializeField] private float jinkSpeed = 10f;
        [SerializeField] private float jinkDuration = 0.25f;
        [SerializeField] private float jinkCooldown = 1.4f;

        [Header("Custom movement")]
        [Tooltip("Turn on when another component moves this fly. Call SetExternalVelocity so the lead marker can predict it. Leave off for the built-in buzz. Custom movement should stop while GameSession.GameplayPaused is set.")]
        [SerializeField] private bool useCustomMovement;

        public event Action<FlyPrey> Caught;

        private static readonly List<FlyPrey> active = new List<FlyPrey>();

        /// <summary>Every fly switched on in the loaded scenes, on every machine. Hazard plants check them on the host.</summary>
        public static IReadOnlyList<FlyPrey> Active => active;

        // Domain reload is off in this project: start each play session with an empty list.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => active.Clear();

        public Vector3 Velocity { get; private set; }
        public int EvolutionPoints => Mathf.RoundToInt(evolutionPoints * Traits.Get(Stat.EvolutionPointsPerCatch));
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
        private float jinkTimeLeft;
        private float jinkCooldownLeft;
        private bool isCaught;
        private Vector3 lastPosition;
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
            jinkCooldownLeft = Mathf.Max(0f, jinkCooldownLeft - dt);
            jinkTimeLeft = Mathf.Max(0f, jinkTimeLeft - dt);

            if (jinkCooldownLeft <= 0f && TryFindHunter(panicRadius, out Vector3 threat)) StartJink(threat);

            Vector3 velocity;
            if (jinkTimeLeft > 0f)
            {
                velocity = heading * jinkSpeed;
            }
            else
            {
                legTimer -= dt;
                if (legTimer <= 0f) PickNewLeg();
                velocity = Vector3.Slerp(Velocity.sqrMagnitude > 0.01f ? Velocity.normalized : heading, heading, turnRate * dt) * speed;
            }

            Velocity = velocity;
            transform.position += velocity * dt;
            if (velocity.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(velocity);
        }

        private void TrackRemoteVelocity()
        {
            float dt = Time.deltaTime;
            Vector3 position = transform.position;
            if (dt > 0f) Velocity = (position - lastPosition) / dt;
            lastPosition = position;
        }

        private void PickNewLeg()
        {
            // Head to a random point in the area. Picking points (not directions) keeps flies inside the box.
            Vector3 point = areaCentre + Vector3.Scale(new Vector3(
                UnityEngine.Random.Range(-1f, 1f),
                UnityEngine.Random.Range(-1f, 1f),
                UnityEngine.Random.Range(-1f, 1f)), areaHalfSize);

            Vector3 toPoint = point - transform.position;
            if (toPoint.sqrMagnitude > 0.01f) heading = toPoint.normalized;
            legTimer = UnityEngine.Random.Range(minLegTime, maxLegTime);
        }

        /// <summary>
        /// The bug within <paramref name="radius"/> that this fly should flee: the nearest huntable bug in a
        /// network session (host only; players now, NPC bugs too from Phase 3), or the scene's dragonfly offline. Custom movement uses it too.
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

        private void StartJink(Vector3 threat)
        {
            // Dodge sideways relative to the hunter's approach, with a little up or down.
            Vector3 away = (transform.position - threat).normalized;
            Vector3 side = Vector3.Cross(away, Vector3.up);
            if (side.sqrMagnitude < 0.01f) side = Vector3.right;
            side.Normalize();
            if (UnityEngine.Random.value < 0.5f) side = -side;

            heading = (side + away * 0.5f + Vector3.up * UnityEngine.Random.Range(-0.4f, 0.4f)).normalized;
            jinkTimeLeft = jinkDuration;
            jinkCooldownLeft = jinkCooldown;
        }

        /// <summary>Flies and NPC moths are fair game for a dragonfly. Other hunters leave them alone.</summary>
        public int TryCatch(SpeciesId hunter, Vector3 hunterPosition) =>
            hunter == SpeciesId.Dragonfly ? GetCaught() : -1;

        /// <summary>Called by <see cref="DragonflyCatcher"/>. Returns the EP awarded, including a rare-gene bonus.</summary>
        public int GetCaught()
        {
            if (isCaught) return 0;
            isCaught = true;
            int ep = EvolutionPoints;
            if (RunState.Instance != null) RunState.Instance.AddCatch(ep, 0f);
            if (rareGene != null) ep += rareGene.NotifyCaught();

            if (IsRemoteCopy)
            {
                // Hide it now so the catch feels instant; the host's despawn removes it shortly after.
                RequestRemovalRpc();
                gameObject.SetActive(false);
                return ep;
            }

            Caught?.Invoke(this);
            NetSession.Remove(gameObject);
            return ep;
        }

        [Rpc(SendTo.Server)]
        private void RequestRemovalRpc()
        {
            // Two players can reach the same fly in the same moment; the first request wins.
            if (isCaught) return;
            isCaught = true;
            Caught?.Invoke(this);
            NetSession.Remove(gameObject);
        }
    }
}
