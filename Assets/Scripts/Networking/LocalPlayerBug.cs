using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using DragonflyHunter.UI;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// The single-player adult (the dragonfly or the moth) as a marsh bug, so NPCs sense it the same way they sense a networked player.
    /// It is listed in <see cref="MarshBugs"/> only while it is switched on, so a nymph (the adult body off) or
    /// a session (the networked bug stands in) takes it out of the list. Huntable only while the run is alive,
    /// unpaused, and no session is running.
    /// Offline this machine decides the world, so it also keeps its own combat vitals: NPC bites resolve against
    /// them, and its own bite input resolves here with <see cref="MarshStrikes"/>, the same as on a host.
    /// It wears the lineage's parts build; Razor Wings cut whatever it dashes through. Snapping Jaws, bite reach and Scale Dust Legs
    /// work here as on the host (see <see cref="PlayerCombat"/>). A moth's Dust Burst is released
    /// here too, and slows and blinds the NPCs inside the cloud. It shows the Creature Editor build the player wears for its
    /// species (<see cref="WornBlueprintLook"/>), as the networked bugs do online.
    /// </summary>
    public class LocalPlayerBug : MonoBehaviour, IMarshBug, ICombatBug, IPartBuildCarrier
    {
        [Tooltip("How far, in metres, a bite looks for a target. The rules still check the species' strike range.")]
        [SerializeField] private float biteReach = 3.5f;
        [Tooltip("How far off the look direction a target may be and still be picked (dot product, -1 to 1).")]
        [SerializeField] private float biteCone = 0.2f;

        private readonly BugVitals vitals = new BugVitals();
        private IChaseTarget controller;
        private IAbilityFlyer flyer;
        private readonly DustField dust = new DustField();
        private DragonflyHunger hunger;
        private LocalCombat local;
        private bool wasDarting;
        private readonly DashCuts cuts = new DashCuts();
        private readonly AfterDartBite afterDart = new AfterDartBite();
        private readonly ScaleDustTrigger scaleDust = new ScaleDustTrigger();

        public Transform Body => transform;
        public SpeciesId Species => GameSession.Exists ? GameSession.Instance.Lineage.SpeciesId : SpeciesId.Dragonfly;
        public bool IsPlayerControlled => true;
        public int LineageId => PlayerLineage.Local;
        public bool IsHuntable =>
            isActiveAndEnabled && !NetSession.IsActive && !GameSession.GameplayPaused &&
            RunState.Instance != null && !RunState.Instance.IsDead;
        public Vector3 Velocity => controller != null ? controller.Velocity : Vector3.zero;
        public bool StunsPredators => RunState.Instance != null && RunState.Instance.PredatorsStunned;

        public IMarshBug Bug => this;
        public BugVitals Vitals => vitals;
        public bool IsDashing => flyer != null && flyer.Abilities.IsDashing;
        public PartBuild Build => GameSession.Instance.LocalBuild;

        private void Awake()
        {
            controller = GetComponent<IChaseTarget>();
            flyer = GetComponent<IAbilityFlyer>();
            hunger = GetComponent<DragonflyHunger>();
        }

        private void OnEnable()
        {
            MarshBugs.Register(this);
            // Offline the adult wears the Adult Blueprint its juvenile was tinted from (the molt handoff, re-read when the loadout changes).
            WornBlueprintLook.Ensure(gameObject).Show(JuvenileBlueprintTint.For(Species).Payload, Species);
            if (flyer == null) return;
            flyer.Abilities.DashStarted += OnDash;
            flyer.Abilities.BurstUsed += OnBurst;
        }

        private void OnDisable()
        {
            MarshBugs.Unregister(this);
            if (flyer != null)
            {
                flyer.Abilities.DashStarted -= OnDash;
                flyer.Abilities.BurstUsed -= OnBurst;
            }
            dust.Clear();
            afterDart.Reset();
            scaleDust.Reset();
            // The adult body goes off when the next life starts: its vitals end with it.
            vitals.Clear();
        }

        private void Update()
        {
            if (NetSession.IsActive)
            {
                vitals.Clear();
                return;
            }
            if (local == null) local = FindAnyObjectByType<LocalCombat>();

            if (!vitals.Hatched)
            {
                if (!IsHuntable) return;
                vitals.Hatch(MarshStrikes.IdOf(transform), LineageId, Species, LifeStageId.Adult, true, Traits.VitalityScale);
            }
            // A death ends this body's life; the next one hatches fresh.
            if (RunState.Instance != null && RunState.Instance.IsDead)
            {
                vitals.Clear();
                return;
            }

            bool inPlay = IsHuntable;
            vitals.Tick(Time.deltaTime, inPlay && FlightInput.FleeHeld, LocalCombat.LocalAbsorbs);

            bool darting = controller != null && controller.IsDarting;
            if (darting && !wasDarting && inPlay) vitals.TryDodge();
            wasDarting = darting;
            afterDart.Tick(Time.deltaTime, darting || IsDashing);
            scaleDust.Tick(Time.deltaTime);
            if (inPlay && Build.HasAbility(PartAbility.DashDamage)) CutWhileDarting(IsDashing);
            if (dust.HasClouds) dust.Tick(Time.deltaTime, this, SpeciesCombatProfile.For(Species));

            bool canBite = MarshStrikes.AdultBites(Species) && !Build.HasDrawback(PartDrawback.NoBite);
            if (local != null)
                local.ReportVitals(vitals.Vitality, vitals.MaxVitality, vitals.State.SpawnProtectionRemaining, canBite);

            if (!canBite || !inPlay || !FlightInput.BitePressed) return;
            ICombatBug target = PickTarget();
            if (target != null)
            {
                BugStrikeResult result = MarshStrikes.Strike(this, target, afterDart.Ready);
                if (result.Committed) afterDart.Consume();
            }
            else if (local != null) local.Say("Nothing in reach to bite", false);
        }

        private void OnDash() => cuts.NewPass();

        /// <summary>Offline this machine decides the world: the burst is released here at once.</summary>
        private void OnBurst()
        {
            if (NetSession.IsActive || !IsHuntable) return;
            SpeciesCombatProfile profile = SpeciesCombatProfile.For(Species);
            if (vitals.Hatched) dust.Release(transform.position, this, profile);
            DustCloudFx.Play(transform.position, profile);
        }

        private void CutWhileDarting(bool darting)
        {
            if (!cuts.Track(darting)) return;
            Vector3 here = transform.position;
            float strength = Build.AbilityStrength(PartAbility.DashDamage);
            var bugs = MarshBugs.All;
            for (int i = bugs.Count - 1; i >= 0; i--)
            {
                IMarshBug other = bugs[i];
                if (ReferenceEquals(other, this) || other == null || other.Body == null || !other.IsHuntable) continue;
                if ((other.Body.position - here).sqrMagnitude > MarshStrikes.DashCutReach * MarshStrikes.DashCutReach) continue;
                ICombatBug combat = other as ICombatBug ?? other.Body.GetComponent<ICombatBug>();
                if (combat == null || !cuts.TryAdd((ulong)MarshStrikes.IdOf(other.Body))) continue;
                MarshStrikes.DashCut(this, combat, strength);
            }
        }

        private ICombatBug PickTarget()
        {
            Vector3 here = transform.position;
            Vector3 forward = controller != null ? controller.LookRotation * Vector3.forward : transform.forward;
            ICombatBug best = null;
            float bestDistance = float.MaxValue;
            float reach = MarshStrikes.BiteReachFor(this, biteReach);
            var bugs = MarshBugs.All;
            for (int i = 0; i < bugs.Count; i++)
            {
                IMarshBug other = bugs[i];
                if (ReferenceEquals(other, this) || other == null || other.Body == null || !other.IsHuntable) continue;
                Vector3 to = other.Body.position - here;
                float distance = to.magnitude;
                if (distance > reach || distance >= bestDistance) continue;
                if (distance > 1f && Vector3.Dot(forward, to / distance) < biteCone) continue;
                ICombatBug combat = other as ICombatBug ?? other.Body.GetComponent<ICombatBug>();
                if (combat == null) continue;
                best = combat;
                bestDistance = distance;
            }
            return best;
        }

        public void OnStruck(in BugStrikeResult result, ICombatBug attacker)
        {
            // Scale Dust Legs: offline this machine decides the world, so the attacker is dusted here.
            if (result.Outcome == StrikeOutcome.Hit && attacker != null && scaleDust.TryTrigger(Build, out float seconds))
            {
                IDustable target = attacker as IDustable ?? (attacker as Component)?.GetComponent<IDustable>();
                target?.Dust(seconds);
                DustCloudFx.Play(transform.position, SpeciesCombatProfile.For(SpeciesId.Moth));
            }
            if (local == null) local = FindAnyObjectByType<LocalCombat>();
            if (local == null) return;
            BugCombatant a = attacker.Vitals.State;
            local.HandleBitten(result.Outcome, result.Damage, a.Species, a.IsPlayer, a.LineageId,
                attacker.Bug.Body.position, transform.position);
        }

        public void OnBiteResolved(in BugStrikeResult result, ICombatBug target)
        {
            if (local != null) local.HandleOwnBite(result, target.Vitals.State, hunger, Species);
            if (result.Landed) NpcHitMarks.Report(target, result.DefenderVitality, target.Vitals.MaxVitality, result.Eaten);
        }
    }
}
