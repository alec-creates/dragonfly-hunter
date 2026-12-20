using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// Holds the state of the current run: evolution points, growth, and whether the player is alive.
    /// One instance per scene. Other scripts read it through <see cref="Instance"/> and listen to its events.
    /// Threat intensity and one-shot feedback beats travel through here too, so presentation can listen
    /// without a second singleton. Awake runs early so listeners can subscribe before the first FixedUpdate.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    public class RunState : MonoBehaviour
    {
        public static RunState Instance { get; private set; }

        [Tooltip("Growth needed before the nymph can molt into an adult.")]
        [SerializeField] private float growthToMolt = 100f;
        [Tooltip("Growth each tadpole gives. Quick Test Mode uses it to molt after a few catches.")]
        [SerializeField] private float growthPerTadpole = 10f;

        public int EvolutionPoints { get; private set; }
        public float Growth { get; private set; }
        public float GrowthToMolt => QuickTest.Enabled ? growthPerTadpole * QuickTest.TadpolesToMolt : growthToMolt;
        public float GrowthNormalized => Mathf.Clamp01(Growth / GrowthToMolt);
        // Food pays a fraction of the bar (100 / 12), and float sums of it land a hair short of a whole bar.
        private const float GrowthSlack = 0.001f;
        public bool ReadyToMolt => Growth >= GrowthToMolt - GrowthSlack;

        /// <summary>
        /// Growth one standard food pays (<see cref="JuvenilePacing"/>): the lineage's juvenile fills the bar after its
        /// catalog food budget. Quick Test Mode keeps a tadpole's growth so it still molts after a few catches.
        /// </summary>
        public float GrowthPerFood => QuickTest.Enabled
            ? growthPerTadpole
            : JuvenilePacing.GrowthPerFood(GameSession.Exists ? GameSession.Instance.Lineage.SpeciesId : SpeciesId.Dragonfly, growthToMolt);

        /// <summary>The juvenile HUD's molt bar label, such as "Molt 5/12" (food eaten of the food that fills the bar).</summary>
        public string MoltLabel => JuvenilePacing.ProgressLabel(Growth, GrowthToMolt, GrowthPerFood);
        public bool IsDead { get; private set; }

        /// <summary>
        /// Gene Samples carried this life. Kept through the molt, emptied by extracting or by dying (the marsh drops them
        /// as Gene Pods before the next life starts), and cleared when a new life begins.
        /// </summary>
        public AbdomenLoot Abdomen { get; } = new AbdomenLoot();
        public string DeathCause { get; private set; }

        /// <summary>Predator hits this life stage can still survive (Thick Exoskeleton mutation).</summary>
        public int ShieldsLeft { get; private set; }
        public bool IsInvulnerable => Time.time < invulnerableUntil;
        /// <summary>Unscaled time when a shield last saved the player, for the HUD flash.</summary>
        public float LastShieldTime { get; private set; } = -100f;

        public bool PredatorsStunned => Time.time < predatorsStunnedUntil;
        public bool HuskBurstActive => Time.time < huskBurstUntil;
        public Vector3 HuskBurstDirection { get; private set; }

        private const float InvulnerableSeconds = 2f;
        private const float HuskStunSeconds = 1.35f;
        private const float HuskBurstSeconds = 0.5f;
        private float invulnerableUntil;
        private float predatorsStunnedUntil;
        private float huskBurstUntil;

        /// <summary>Raised whenever EP or growth changes.</summary>
        public event Action Changed;
        /// <summary>Raised once, the moment growth first reaches the molt threshold.</summary>
        public event Action MoltReady;
        /// <summary>Raised once when the player dies.</summary>
        public event Action Died;
        /// <summary>
        /// Raised when a new life starts in this scene without a reload: the live marsh starts the next
        /// juvenile after death or egg-laying instead of loading the nymph scene.
        /// </summary>
        public event Action Respawned;

        /// <summary>Smoothed danger, 0 calm to 1 critical. The threat presenter writes this each frame.</summary>
        public float ThreatIntensity { get; private set; }
        /// <summary>Raised when <see cref="ThreatIntensity"/> changes by a visible step.</summary>
        public event Action<float> ThreatChanged;
        /// <summary>Lock-on, dive, shield, strike, catch, and mid-run moments. Not raised for sustained threat.</summary>
        public event Action<ThreatBeat> Feedback;
        public ThreatBeat LastBeat { get; private set; }
        public float LastBeatUnscaledTime { get; private set; } = -100f;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;

            // Carry evolution points over from the previous phase or generation.
            if (GameSession.Exists) EvolutionPoints = GameSession.Instance.EvolutionPoints;
            ShieldsLeft = Traits.ShieldsPerStage;
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>Called by prey when the player catches it.</summary>
        public void AddCatch(int evolutionPoints, float growth)
        {
            if (IsDead) return;

            bool wasReady = ReadyToMolt;
            EvolutionPoints += evolutionPoints;
            Growth += growth;
            Changed?.Invoke();

            // Halfway growth is an instar molt. OfferInstar ignores repeats, and a catch that
            // jumps past the mark still opens it, including in Quick Test Mode.
            if (GrowthToMolt > 0f && Growth >= GrowthToMolt * 0.5f - GrowthSlack && GameSession.Exists && !GameSession.Instance.InAdultStage)
                GameSession.Instance.OfferInstar();

            if (!wasReady && ReadyToMolt) MoltReady?.Invoke();
        }

        /// <summary>EP that does not move the growth bar (ambush bonus, clutch bonus).</summary>
        public void AddEvolutionPoints(int points)
        {
            if (IsDead || points <= 0) return;
            EvolutionPoints += points;
            Changed?.Invoke();
        }

        /// <summary>
        /// Ends the run, unless a shield absorbs it. Predators pass shieldable = true; starvation does not.
        /// Safe to call more than once; only the first death counts.
        /// </summary>
        public void Kill(string cause, bool shieldable = true) => ResolveKill(cause, shieldable, Vector3.zero, false);

        /// <summary>
        /// Abandon Run: unbanked Gene Samples are dropped (no pods left behind), then the life ends like a death that no
        /// shield stops, so the recap and Species Select follow. Returns false when the life is already over.
        /// </summary>
        public bool Abandon()
        {
            if (IsDead) return false;
            RunAbandon.DropUnbankedSamples(Abdomen);
            ResolveKill(RunAbandon.Cause, false, Vector3.zero, false);
            return true;
        }

        /// <summary>Predator hit. The positions let Molt Husk throw the player away from the attacker.</summary>
        public void KillFromThreat(string cause, Vector3 threatPosition, Vector3 victimPosition)
        {
            Vector3 away = victimPosition - threatPosition;
            away.y = 0f;
            ResolveKill(cause, true, away, true);
        }

        private void ResolveKill(string cause, bool shieldable, Vector3 away, bool hasAway)
        {
            if (IsDead) return;
            if (shieldable)
            {
                if (IsInvulnerable) return;
                if (ShieldsLeft > 0)
                {
                    ShieldsLeft--;
                    invulnerableUntil = Time.time + InvulnerableSeconds;
                    LastShieldTime = Time.unscaledTime;
                    RaiseFeedback(ThreatBeat.ShieldAbsorb);
                    if (Traits.HasHook(MutationHook.MoltHusk))
                    {
                        HuskBurstDirection = hasAway && away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.zero;
                        huskBurstUntil = Time.time + HuskBurstSeconds;
                        predatorsStunnedUntil = Time.time + HuskStunSeconds;
                        RaiseFeedback(ThreatBeat.HuskBurst);
                    }
                    return;
                }
            }

            IsDead = true;
            DeathCause = cause;
            if (GameSession.Exists) GameSession.Instance.OnPlayerDied();
            Died?.Invoke();
        }

        /// <summary>
        /// Starts a fresh life in the same scene: alive, no growth, shields refilled, and EP taken from the
        /// lineage again (a new lineage's starting bonus, or what is left after evolution spending).
        /// </summary>
        public void BeginNewLife()
        {
            IsDead = false;
            DeathCause = null;
            Growth = 0f;
            Abdomen.Clear();
            EvolutionPoints = GameSession.Exists ? GameSession.Instance.EvolutionPoints : 0;
            ShieldsLeft = Traits.ShieldsPerStage;
            invulnerableUntil = 0f;
            predatorsStunnedUntil = 0f;
            huskBurstUntil = 0f;
            SetThreatIntensity(0f);
            Changed?.Invoke();
            Respawned?.Invoke();
        }

        /// <summary>
        /// Molting in the live marsh: the same life moves to its next stage. Growth starts over and shields refill,
        /// as they did when the adult phase was its own scene; EP and everything else carry on.
        /// </summary>
        public void BeginStage()
        {
            Growth = 0f;
            EvolutionPoints = GameSession.Exists ? GameSession.Instance.EvolutionPoints : EvolutionPoints;
            ShieldsLeft = Traits.ShieldsPerStage;
            invulnerableUntil = 0f;
            predatorsStunnedUntil = 0f;
            huskBurstUntil = 0f;
            SetThreatIntensity(0f);
            Changed?.Invoke();
        }

        /// <summary>Publishes the aggregated threat. Small steps are ignored so listeners are not woken every frame.</summary>
        public void SetThreatIntensity(float value)
        {
            value = Mathf.Clamp01(value);
            if (value <= 0.0001f) value = 0f;
            if (Mathf.Abs(value - ThreatIntensity) < 0.01f && !(ThreatIntensity > 0f && value <= 0f)) return;
            ThreatIntensity = value;
            ThreatChanged?.Invoke(value);
        }

        /// <summary>Raises a one-shot beat. Gameplay calls this; presentation listens.</summary>
        public void RaiseFeedback(ThreatBeat beat)
        {
            LastBeat = beat;
            LastBeatUnscaledTime = Time.unscaledTime;
            Feedback?.Invoke(beat);
        }

        public bool FeedbackFresh(ThreatBeat beat, float seconds) =>
            LastBeat == beat && Time.unscaledTime - LastBeatUnscaledTime <= seconds;

    }
}
