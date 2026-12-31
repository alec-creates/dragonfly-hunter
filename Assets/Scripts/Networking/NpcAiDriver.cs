using System;
using DragonflyHunter.Core;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// Runs one NPC's <see cref="NpcAiBrain"/> where the world is decided (offline, or on the host); on a client it does
    /// nothing and the host's synced transform moves the bug. Each frame it reports the bug and every marsh bug within
    /// <see cref="SenseRadius"/> to the brain (with <see cref="MarshSight"/> visibility, closing speed and combat profile),
    /// steers and moves the body from the decision, on its leash and inside the marsh
    /// (<see cref="NpcRoam"/>), and resolves a wanted strike with
    /// <see cref="MarshStrikes"/>. The brain's home is the centre of the area the spawner gave it (a spawn zone of the
    /// marsh layout, or the old habitat box).
    /// The tuning comes from the profile the spawner passes, else this component's own <see cref="profile"/>, else
    /// <see cref="NpcAiTuning.CreateDefault"/> for the bug's kind, so NPCs work before any profile asset exists.
    /// Hunger rises over time and a bite that eats something feeds it. A mantis ambushes on its
    /// <see cref="MantisAmbushTracker"/>; every NPC keeps a <see cref="StillnessTracker"/> that its visibility reads.
    /// <see cref="NpcBug"/> adds this component if the prefab lacks it.
    /// </summary>
    [RequireComponent(typeof(NpcBug))]
    public class NpcAiDriver : MonoBehaviour
    {
        /// <summary>How far, in metres, an NPC can sense other bugs at full visibility.</summary>
        public const float SenseRadius = 16f;
        private const int MaxContacts = 24;
        /// <summary>Calm and returning top speed, as a multiple of patrol speed: the default patrol urgency (0.5) is patrol speed.</summary>
        private const float CalmSpeedScale = 2f;

        [Tooltip("Optional. Used when the spawner passes no profile. With neither, the code defaults for the bug's kind are used.")]
        [SerializeField] private NpcAiProfile profile;
        [Tooltip("Hunger gained per second (0 full, 1 starving).")]
        [SerializeField] private float hungerPerSecond = 0.01f;
        [Tooltip("Highest hunger a freshly spawned NPC can start with; each one rolls a start between 0 and this.")]
        [Range(0f, 1f)] [SerializeField] private float maxStartHunger = 0.4f;
        [Tooltip("Hunger removed by a bite that eats its target.")]
        [Range(0f, 1f)] [SerializeField] private float mealSize = 0.6f;
        [Tooltip("Seconds between new rolls for a borderline cannibal hunt, so hunger is weighed about once a second, not every frame.")]
        [SerializeField] private float rivalRollSeconds = 1f;

        private readonly NpcAiContact[] contacts = new NpcAiContact[MaxContacts];
        private readonly IMarshBug[] contactBugs = new IMarshBug[MaxContacts];
        // The combat body of the bug in the same contact slot, kept while that same bug stays in it.
        private readonly ICombatBug[] contactFighters = new ICombatBug[MaxContacts];

        private NpcBug bug;
        private NpcAiBrain brain;
        private NpcBugKind kind;
        private NpcHunger hunger;
        private NpcSpeciesProfile movement;
        private MantisAmbushTracker mantis;
        private StillnessTracker stillness;
        private float stillnessReduction;
        private SeededNpcRandom rivalRandom;
        private float rivalRoll = float.NaN;
        private float nextRivalRoll;
        private Vector3 areaCentre;
        private Vector3 areaHalfSize = new Vector3(10f, 2f, 10f);
        private Rect bounds;
        private float cruiseHeight;
        private float strikeReady;
        private ICombatBug rival;
        private float rivalUntil;

        /// <summary>The last decision, for tests and the Inspector.</summary>
        public NpcAiDecision LastDecision { get; private set; }
        public NpcAiBrain Brain => brain;
        /// <summary>0 full to 1 starving.</summary>
        public float Hunger => hunger != null ? hunger.Value : 0f;

        /// <summary>This bug's own terms for <see cref="MarshSight"/>: no parts, and its stillness.</summary>
        public VisibilityFactors SightFactors =>
            stillness != null ? new VisibilityFactors(1f, 1f, stillness.Charge, stillnessReduction) : VisibilityFactors.Open;

        /// <summary>Called through <see cref="NpcBug.Begin"/> right after the spawner instantiates the bug.</summary>
        public void Begin(NpcBug owner, NpcAiProfile spawnerProfile, int seed, Vector3 centre, Vector3 halfSize, Rect roamBounds)
        {
            bug = owner;
            areaCentre = centre;
            areaHalfSize = halfSize;
            bounds = roamBounds;
            kind = NpcFoodWeb.KindOf(bug.Species);
            movement = NpcSpeciesProfile.Get(bug.Species);

            NpcAiTuning tuning = NpcAiProfile.Resolve(spawnerProfile != null ? spawnerProfile : profile, kind, out string problem);
            if (problem != null) Debug.LogWarning(problem, this);
            var home = new NpcPlanePoint(centre.x, centre.z);
            // The combat config turns on the cannibal hunt for species that allow it.
            brain = new NpcAiBrain(tuning, home, new SeededNpcRandom(seed), MarshStrikes.Combat);

            var startRandom = new SeededNpcRandom(seed ^ 0x2c1b3c6d);
            hunger = new NpcHunger(Mathf.Max(0f, hungerPerSecond), startRandom.NextUnitFloat() * maxStartHunger);
            rivalRandom = new SeededNpcRandom(seed ^ 0x51f2c0e3);
            var heightRandom = new SeededNpcRandom(seed ^ 0x5bd1e995);
            cruiseHeight = Mathf.Lerp(-0.4f, 0.6f, heightRandom.NextUnitFloat()) * areaHalfSize.y;

            if (bug.Species == SpeciesId.PrayingMantis)
            {
                mantis = new MantisAmbushTracker();
                stillness = mantis.Stillness;
                stillnessReduction = MantisCamouflageTuning.Default.VisibilityReduction;
            }
            else
            {
                mantis = null;
                stillness = new StillnessTracker();
                stillnessReduction = BugVisibility.DefaultStillnessReduction;
            }
        }

        /// <summary>A dragonfly bit this NPC dragonfly: chase it and bite back for a while.</summary>
        public void HoldGrudge(ICombatBug attacker)
        {
            rival = attacker;
            rivalUntil = Time.time + bug.GrudgeSeconds;
        }

        /// <summary>A bite of this NPC ate its target.</summary>
        public void Fed() => hunger?.Eat(mealSize);

        private void Update()
        {
            if (brain == null || bug == null || bug.IsDead || bug.IsRemoteCopy || !NetSession.HasWorldAuthority) return;

            float dt = Time.deltaTime;
            bug.TickEffects(dt);
            if (!NetSession.IsActive && GameSession.GameplayPaused)
            {
                bug.SetVelocity(Vector3.zero);
                return;
            }

            hunger.Tick(dt);
            RollRivalIfDue();
            int count = Sense();
            BugCombatant body = bug.Vitals.State;
            Vector3 here = transform.position;
            var self = new NpcAiSelf(MarshStrikes.IdOf(transform), 0, kind, new NpcPlanePoint(here.x, here.z), true,
                hunger.Value, mantis != null && mantis.IsLungeReady,
                new NpcAiCombat(body.Stage, body.Instar, body.Vitality, body.SpawnProtectionRemaining));
            NpcAiDecision decision = brain.Tick(dt, self, new ReadOnlySpan<NpcAiContact>(contacts, 0, count), rivalRoll);
            LastDecision = decision;

            Vector3 direction = new Vector3(decision.Direction.X, 0f, decision.Direction.Z);
            float speed = movement.PatrolSpeed * decision.Urgency * TopSpeedScale(decision.State);
            if (decision.WantsStrike) TryStrike(decision, count);
            bug.Vitals.Tick(dt, decision.State == NpcAiState.Flee, false);
            bool grudge = !brain.IsDodging && FollowGrudge(ref direction);
            if (grudge) speed = movement.PatrolSpeed * bug.ChaseSpeedScale;

            speed *= bug.DustSpeedScale;
            speed *= bug.Hazards.SpeedScale;
            Vector3 desired = direction.sqrMagnitude > 0.0001f ? direction.normalized * speed : Vector3.zero;
            desired = KeepInReach(desired, decision.State, grudge);
            if (bug.Hazards.IsHeld) desired = Vector3.zero;
            Vector3 velocity = Vector3.Lerp(bug.Velocity, desired, 1f - Mathf.Exp(-bug.Steering * dt));
            float moved = velocity.magnitude;
            if (mantis != null) mantis.Tick(dt, moved);
            else stillness.Tick(dt, moved);
            Move(velocity, dt);
        }

        private float TopSpeedScale(NpcAiState state)
        {
            switch (state)
            {
                case NpcAiState.Flee: return bug.FleeSpeedScale;
                case NpcAiState.Hunt: return bug.ChaseSpeedScale;
                default: return CalmSpeedScale;
            }
        }

        private void RollRivalIfDue()
        {
            if (!brain.HuntsRivals || Time.time < nextRivalRoll) return;
            nextRivalRoll = Time.time + Mathf.Max(0.1f, rivalRollSeconds);
            rivalRoll = rivalRandom.NextUnitFloat();
        }

        /// <summary>Fills the reused contact buffer from the marsh's bug list: every live bug within sensing range.</summary>
        private int Sense()
        {
            int count = 0;
            Vector3 here = transform.position;
            Vector3 ownVelocity = bug.Velocity;
            float senseSqr = SenseRadius * SenseRadius;
            var bugs = MarshBugs.All;
            for (int i = 0; i < bugs.Count && count < MaxContacts; i++)
            {
                IMarshBug other = bugs[i];
                if (ReferenceEquals(other, bug) || other == null || other.Body == null) continue;
                Vector3 toOther = other.Body.position - here;
                float sqr = toOther.sqrMagnitude;
                if (sqr > senseSqr) continue;
                float distance = Mathf.Sqrt(sqr);
                Vector3 bearing = distance > 0.0001f ? toOther / distance : Vector3.zero;
                float approach = -Vector3.Dot(other.Velocity, bearing);
                float closing = approach + Vector3.Dot(ownVelocity, bearing);

                // A hatched combat body makes the row a possible cannibal rival; anything else is food chain only.
                NpcAiCombat combat = NpcAiCombat.Unknown;
                ICombatBug fighter = FighterIn(count, other);
                if (fighter != null && fighter.Vitals != null && fighter.Vitals.Hatched)
                {
                    BugCombatant b = fighter.Vitals.State;
                    combat = new NpcAiCombat(b.Stage, b.Instar, b.Vitality, b.SpawnProtectionRemaining);
                }

                Vector3 position = other.Body.position;
                // The real lineage: one id for all of a player's bugs, 0 for NPC backfill, so family immunity can trip.
                contacts[count] = new NpcAiContact(MarshStrikes.IdOf(other.Body), other.LineageId, NpcFoodWeb.KindOf(other.Species),
                    new NpcPlanePoint(position.x, position.z), other.IsPlayerControlled, other.IsHuntable,
                    MarshSight.Of(other), closing, combat, approach);
                contactBugs[count] = other;
                contactFighters[count] = fighter;
                count++;
            }
            for (int i = count; i < MaxContacts; i++)
            {
                contactBugs[i] = null;
                contactFighters[i] = null;
            }
            return count;
        }

        /// <summary>
        /// The combat body of <paramref name="other"/>, looked up again whenever the slot held another bug, or its combat
        /// body is missing or destroyed.
        /// </summary>
        private ICombatBug FighterIn(int slot, IMarshBug other)
        {
            if (other is ICombatBug own) return own;
            ICombatBug kept = contactFighters[slot];
            return ReferenceEquals(contactBugs[slot], other) && IsAlive(kept) ? kept : other.Body.GetComponent<ICombatBug>();
        }

        private void TryStrike(in NpcAiDecision decision, int count)
        {
            if (!decision.HasTarget || bug.Blinded) return;
            IMarshBug target = null;
            for (int i = 0; i < count; i++)
            {
                if (contacts[i].Id != decision.TargetId) continue;
                target = contactBugs[i];
                break;
            }
            if (target == null || !target.IsHuntable || target.StunsPredators) return;
            ICombatBug defender = target as ICombatBug ?? target.Body.GetComponent<ICombatBug>();
            if (defender == null) return;

            if (mantis != null)
            {
                // The tracker owns the camouflage charge and the lunge cooldown; the bite reads both from it.
                float distance = Vector3.Distance(transform.position, target.Body.position);
                bug.Vitals.Set(bug.Vitals.State.WithAmbushReady(mantis.IsAmbushReady).WithStrikeCooldown(mantis.LungeCooldownRemaining));
                BugStrikeResult result = MarshStrikes.Strike(bug, defender);
                // A committed swing is a lunge: the ambush milestone and the charge reset still happen.
                if (result.Committed) mantis.TryLunge(distance);
                return;
            }

            if (Time.time < strikeReady) return;
            strikeReady = Time.time + bug.StrikeCooldown;
            MarshStrikes.Strike(bug, defender);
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
            if (toRival.magnitude <= bug.GrudgeBiteRange && Time.time >= strikeReady && !bug.Blinded)
            {
                strikeReady = Time.time + bug.StrikeCooldown;
                MarshStrikes.Strike(bug, rival);
            }
            return true;
        }

        private static bool IsAlive(ICombatBug other) =>
            other is UnityEngine.Object unityObject ? unityObject != null : other != null;

        /// <summary>
        /// Holds the bug inside the marsh and on its leash without ever turning it round. A territorial hunt is left to the
        /// brain, which breaks it off at the leash and flies home. Flyers drift toward their cruising height.
        /// </summary>
        private Vector3 KeepInReach(Vector3 desired, NpcAiState state, bool grudge)
        {
            Vector3 here = transform.position;
            var position = new Vector2(here.x, here.z);
            var flat = new Vector2(desired.x, desired.z);
            bool brainHoldsLeash = state == NpcAiState.Hunt && brain.Tuning.IsTerritorial && !grudge;
            if (!brainHoldsLeash)
                flat = NpcRoam.OnLeash(position, flat, new Vector2(areaCentre.x, areaCentre.z), brain.Tuning.HuntLeash(hunger.Value));
            flat = NpcRoam.InBounds(position, flat, bounds);
            desired.x = flat.x;
            desired.z = flat.y;

            if (bug.Flies)
            {
                float heightError = cruiseHeight - (here.y - areaCentre.y);
                desired.y += Mathf.Clamp(heightError, -1f, 1f) * movement.PatrolSpeed * 0.5f;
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
            // A knock can outrun the easing; the glass still holds.
            position.x = Mathf.Clamp(position.x, bounds.xMin, bounds.xMax);
            position.z = Mathf.Clamp(position.z, bounds.yMin, bounds.yMax);
            float floor = areaCentre.y - areaHalfSize.y;
            float ceiling = areaCentre.y + areaHalfSize.y;
            position.y = bug.Flies ? Mathf.Clamp(position.y, floor, ceiling) : floor;
            transform.position = position;

            Vector3 flat = new Vector3(velocity.x, 0f, velocity.z);
            if (flat.sqrMagnitude > 0.04f) transform.rotation = Quaternion.LookRotation(flat);
            bug.SetVelocity(velocity);
        }
    }
}
