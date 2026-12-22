using System;
using System.Collections.Generic;
using DragonflyHunter.Adult;
using DragonflyHunter.Core;
using Unity.Netcode;
using UnityEngine;

namespace DragonflyHunter.Networking
{
    /// <summary>
    /// This machine's player in combat and the record of their current life. Bites are decided where the world is
    /// decided (see <see cref="MarshStrikes"/>); this hears the outcome for the local player, by RPC from the host
    /// or directly offline, and turns it into what the player feels: HUD lines and feedback, the kill reward
    /// (Eco-Points banked now, hunger refilled), and death when eaten.
    /// It keeps one <see cref="LifeStatsAccumulator"/> for the whole life, juvenile included (juveniles are local
    /// to each player), and when the life ends, by death or by laying eggs, scores it with
    /// <see cref="LifeScoreRules"/> for the recap and banks <see cref="LifeScoreBreakdown.BankAtDeath"/>. The same score,
    /// plus the species milestones the life met, becomes that species' parts-evolution XP.
    /// </summary>
    public class LocalCombat : MonoBehaviour
    {
        private const float MessageSeconds = 2.5f;

        private readonly LifeStatsAccumulator life = new LifeStatsAccumulator();
        private readonly List<PlayerCombat> players = new List<PlayerCombat>();
        private readonly List<string> milestones = new List<string>(4);

        private RunState run;
        private bool listening;
        private SpeciesId lifeSpecies;
        private LifeStageId juvenileStage;
        // Unique per life in this process, so the playtest log never drops a second life's end as a repeat.
        private int lifeId;

        private bool eatenPending;
        private SpeciesId killerSpecies;
        private bool killerWasPlayer;
        private int killerLineage;

        private float vitalsReportedAt = -100f;

        /// <summary>True while the local player has a body in combat (an adult in play).</summary>
        public bool HasBody => Time.unscaledTime - vitalsReportedAt < 0.3f;
        public float Vitality { get; private set; }
        public float MaxVitality { get; private set; }
        public float ProtectionRemaining { get; private set; }
        public bool CanBite { get; private set; }
        public string Message { get; private set; } = "";
        public float MessageTime { get; private set; } = -100f;
        public bool MessageIsGood { get; private set; }
        public bool MessageFresh => Time.unscaledTime - MessageTime < MessageSeconds;

        /// <summary>Spawned player bugs this machine can see, for the HUD's vitality bars.</summary>
        public IReadOnlyList<PlayerCombat> Players => players;

        /// <summary>The local player took a hit (a bite, a shield spent, a hazard plant), which breaks an extraction channel.</summary>
        public event Action Hurt;

        /// <summary>The life in progress, for tests and the HUD.</summary>
        public LifeStatsAccumulator Life => life;

        private void Start()
        {
            Listen();
            BeginLife();
        }

        private void Listen()
        {
            if (listening) return;
            run = RunState.Instance;
            if (run == null) return;
            run.Died += OnDied;
            run.Respawned += BeginLife;
            listening = true;
        }

        private void OnDestroy()
        {
            if (!listening || run == null) return;
            run.Died -= OnDied;
            run.Respawned -= BeginLife;
        }

        private void BeginLife()
        {
            lifeSpecies = GameSession.Exists ? GameSession.Instance.Lineage.SpeciesId : SpeciesId.Dragonfly;
            SpeciesDefinition definition = SpeciesCatalog.Get(lifeSpecies);
            juvenileStage = definition != null && definition.LifeStages != null && definition.LifeStages.Length > 0
                ? definition.LifeStages[0]
                : LifeStageId.Nymph;
            bool adult = GameSession.Exists && GameSession.Instance.InAdultStage;
            lifeId = PlaytestProbe.BeginLife(lifeSpecies);
            life.Begin(lifeId, LocalLineage, lifeSpecies, adult ? LifeStageId.Adult : juvenileStage, 0, true);
            eatenPending = false;
        }

        // The save's lineage id (distinct per Multiplayer Play Mode window): the same family the host stamps on our bug.
        private static int LocalLineage => PlayerLineage.Local;

        private void Update()
        {
            if (!listening) Listen();
            if (!GameSession.Exists || run == null) return;
            GameSession session = GameSession.Instance;

            // Species Select happens at the start of a juvenile life: follow the pick.
            if (life.IsActive && !session.InAdultStage && session.Lineage.SpeciesId != lifeSpecies) BeginLife();
            if (!life.IsActive) return;

            if (session.GenerationComplete)
            {
                life.AddEggs(ClutchEggs(lifeSpecies));
                Finish(DeathCause.None);
                return;
            }

            if (session.InAdultStage) life.NoteGrowth(LifeStageId.Adult, 0);
            else if (run.GrowthNormalized >= 0.5f) life.NoteGrowth(juvenileStage, 1);

            if (!GameSession.GameplayPaused) life.Tick(Time.deltaTime);
        }

        private static int ClutchEggs(SpeciesId species)
        {
            switch (species)
            {
                case SpeciesId.Moth: return MothRules.ClutchEggs;
                case SpeciesId.PrayingMantis: return MantisRules.OothecaEggs;
                default: return 1;
            }
        }

        private void OnDied()
        {
            DeathCause cause = eatenPending ? DeathCause.Eaten
                : run != null && run.DeathCause == "Starved" ? DeathCause.Starved
                : DeathCause.Environment;
            Finish(cause);
        }

        private void Finish(DeathCause cause)
        {
            if (!life.IsActive) return;
            bool eaten = cause == DeathCause.Eaten;
            life.TryFinish(cause, eaten, killerSpecies, eaten && killerWasPlayer, eaten ? killerLineage : 0, out LifeRecord record);
            eatenPending = false;
            if (record == null || !GameSession.Exists) return;
            LifeScoreBreakdown score = LifeScoreRules.Score(record, MarshStrikes.Score);
            PlaytestProbe.EndLife(record);
            GameSession.Instance.RecordLifeScore(record, score, MilestonesMet(record));
        }

        /// <summary>
        /// The species milestones this life met, from its record (dragonfly) or the moth's own tracker. The account pays a
        /// small XP bonus the first time each one is met.
        /// </summary>
        private List<string> MilestonesMet(LifeRecord record)
        {
            milestones.Clear();
            if (record.Species == SpeciesId.Dragonfly)
            {
                if (record.HasStage && record.HighestStage == LifeStageId.Adult) milestones.Add(SpeciesCatalog.DragonflyNymphGrown);
                if (record.NpcPreyEaten + record.PlayerPreyEaten + record.PvpKills > 0) milestones.Add(SpeciesCatalog.DragonflyFirstHunt);
                if (record.EggsLaid > 0) milestones.Add(SpeciesCatalog.DragonflyReachedPond);
            }
            else if (record.Species == SpeciesId.Moth)
            {
                MothLife moth = FindAnyObjectByType<MothLife>();
                MothLifeTracker tracker = moth != null ? moth.Tracker : null;
                if (tracker == null) return milestones;
                if (tracker.HasFedLarva) milestones.Add(SpeciesCatalog.MothLarvaFed);
                if (tracker.HasRareBloom) milestones.Add(SpeciesCatalog.MothFoundRareBloom);
                if (tracker.HasEvadedPredator) milestones.Add(SpeciesCatalog.MothEvadedPredator);
                if (tracker.HasHostPlant) milestones.Add(SpeciesCatalog.MothHostPlant);
            }
            return milestones;
        }

        // ---------- From the local player's combat body ----------

        /// <summary>Called every frame by the local player's adult while it is in combat.</summary>
        public void ReportVitals(float vitality, float maxVitality, float protection, bool canBite)
        {
            Vitality = vitality;
            MaxVitality = maxVitality;
            ProtectionRemaining = protection;
            CanBite = canBite;
            vitalsReportedAt = Time.unscaledTime;
        }

        /// <summary>Damage from something other than a bite (a hazard plant) still counts as being hurt.</summary>
        public void NotifyHurt() => Hurt?.Invoke();

        public void Say(string message, bool good)
        {
            if (string.IsNullOrEmpty(message)) return;
            Message = message;
            MessageTime = Time.unscaledTime;
            MessageIsGood = good;
        }

        /// <summary>The local player's bite was resolved. <paramref name="victim"/> is the target as it was bitten.</summary>
        public void HandleOwnBite(in BugStrikeResult result, in BugCombatant victim, DragonflyHunger hunger,
            SpeciesId biter = SpeciesId.Dragonfly)
        {
            if (result.Landed) life.ObserveOutgoing(result, victim);
            Say(MarshStrikes.DescribeOwnBite(result, victim.Species, biter), result.Landed);
            // The landed bite's look and feel (burst, hit-stop, camera kick) is HitFeedback's, on every machine.
            if (!result.Landed || !result.Eaten) return;
            if (GameSession.Exists && !GameSession.Instance.InArena) GameSession.Instance.Life.RecordKill();
            if (result.Reward.Granted && GameSession.Exists) GameSession.Instance.BankEcoPoints(result.Reward.EcoPoints);
            // Only the biter's machine logs the kill, so two machines never count it twice.
            PlaytestProbe.RecordKill(lifeId, victim.Species, victim.IsPlayer, result.Reward.Granted ? result.Reward.EcoPoints : 0);
            if (result.Reward.Granted && hunger != null) hunger.Feed(result.Reward.HungerFraction);
        }

        /// <summary>The local player was bitten (or a bite at them was dodged, slipped, or absorbed).</summary>
        public void HandleBitten(StrikeOutcome outcome, float damage, SpeciesId attacker, bool attackerIsPlayer,
            int attackerLineage, Vector3 attackerPosition, Vector3 selfPosition)
        {
            var result = new BugStrikeResult(outcome, damage, 0f, 0f, true, damage > 0f, default);
            if (damage > 0f) life.ObserveIncoming(result);
            if (damage > 0f || outcome == StrikeOutcome.Absorbed) NotifyHurt();
            bool good = outcome == StrikeOutcome.Evaded || outcome == StrikeOutcome.Escaped || outcome == StrikeOutcome.Absorbed;
            Say(MarshStrikes.DescribeBiteTaken(outcome, damage, attacker), good);
            if (run == null) return;

            // A landed bite's red edge and hurt sound are HitFeedback's.
            switch (outcome)
            {
                case StrikeOutcome.Absorbed:
                    // A shield or the grace window took it: spend the shield the way a predator hit does.
                    // Only while one is really up: a stale flag must not turn a blocked bite into a death.
                    if (LocalAbsorbs)
                        run.KillFromThreat("Eaten by a " + MarshStrikes.Name(attacker), attackerPosition, selfPosition);
                    break;
                case StrikeOutcome.Eaten:
                    eatenPending = true;
                    killerSpecies = attacker;
                    killerWasPlayer = attackerIsPlayer;
                    killerLineage = attackerLineage;
                    // The host has already eaten this bug, so no shield can save it now.
                    run.Kill("Eaten by a " + MarshStrikes.Name(attacker), shieldable: false);
                    eatenPending = false;
                    break;
            }
        }

        // ---------- Player registry, for the HUD ----------

        public void AddPlayer(PlayerCombat player)
        {
            if (player != null && !players.Contains(player)) players.Add(player);
        }

        public void RemovePlayer(PlayerCombat player) => players.Remove(player);

        /// <summary>Is the local run in a state where its shield or grace window would take a bite?</summary>
        public static bool LocalAbsorbs
        {
            get
            {
                RunState state = RunState.Instance;
                return state != null && !state.IsDead && (state.IsInvulnerable || state.ShieldsLeft > 0);
            }
        }
    }
}
