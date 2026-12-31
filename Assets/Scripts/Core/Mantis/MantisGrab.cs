using System;
using UnityEngine;

namespace DragonflyHunter.Core
{
    /// <summary>
    /// One attacker's grab: Ready, a wind-up, a resolve against the target the host supplies, then a hold or a miss
    /// recovery. Host-authoritative and deterministic: the host owns one per mantis, drives it with <see cref="Tick"/>,
    /// and applies the damage it reports. Clients only send intents (mash, dash, dust) which the host feeds in through
    /// <see cref="RegisterMash"/>, <see cref="RegisterDash"/> and <see cref="BreakByDust"/>, then render the replicated
    /// phase. There is no clock, no randomness and no scene lookup. A bad step (NaN, infinity, negative) is ignored.
    ///
    /// Anyone wearing forelegs with <see cref="PartAbility.Grab"/> can grab; the hold time is
    /// <see cref="PartBuild.AbilitySeconds"/>, which already takes 0.75x on a foreign body. Reach and damage come from
    /// <see cref="PartStrikeScale"/>. A target's own <see cref="BugCombatant.AbsorbsIncoming"/> (Reed Abdomen's predator
    /// shield, set by the host as for any bite) absorbs the latch and no hold starts; this class does not count shields.
    ///
    /// Damage design: the latch and the per-second hold are fractions of the attacker's stage bite, so a full default
    /// 0.5 s hold on a 100 hp dragonfly deals about 40 and a full raptorial 1 s hold about 60. A 64 hp moth survives the
    /// raptorial hold with about 3 hp left, so the grab alone only just fails to kill it.
    /// The re-grab immunity is kept per attacker object. A host with several mantises that wants it shared must check
    /// <see cref="IsRegrabImmune"/> on the escaped victim's last grabber only; the rule here is deliberately local.
    /// </summary>
    public sealed class MantisGrab
    {
        /// <summary>
        /// Seconds into a hold before pressing the grab or a pounce lets go. A press sooner than this was made at the wind-up,
        /// before its player could have reacted to the hold.
        /// </summary>
        public const float LetGoGuardSeconds = 0.15f;

        private const int NoVictim = -1;
        private static readonly MantisGrabTick Idle = new MantisGrabTick(0f, NoVictim, false, false, MantisGrabRelease.None);

        private readonly MantisGrabTuning tuning;
        private bool canGrab;
        private bool slowMiss;
        private bool breaksOnHit;
        private float holdSeconds;
        private PartStrikeScale strikeScale;

        private float timer;
        private float holdRemaining;
        private float damagePerSecond;
        private float victimBudget;
        private float mashLockout;
        private bool grabRepeated;
        private float immunityRemaining;
        private int immuneVictimId = NoVictim;

        public MantisGrab(MantisGrabTuning tuning, PartBuild build)
        {
            this.tuning = tuning;
            SetBuild(build);
        }

        public MantisGrabPhase Phase { get; private set; }
        public bool IsHolding => Phase == MantisGrabPhase.Holding;
        /// <summary>True from the start of the wind-up until the hold ends: the mantis is loud and cannot be camouflaged.</summary>
        public bool IsBusy => Phase == MantisGrabPhase.WindUp || Phase == MantisGrabPhase.Resolving || Phase == MantisGrabPhase.Holding;
        public bool CanGrab => canGrab;
        public bool CanStart => canGrab && Phase == MantisGrabPhase.Ready;
        /// <summary>The held bug's id while <see cref="IsHolding"/>; -1 otherwise. Movement code pins this bug in place.</summary>
        public int VictimId { get; private set; } = NoVictim;
        /// <summary>The bug of the most recent hold, kept after release so the host can free it.</summary>
        public int LastVictimId { get; private set; } = NoVictim;
        public MantisGrabRelease LastRelease { get; private set; }
        public float HoldSeconds => holdSeconds;
        public float HoldRemaining => holdRemaining;
        public float RecoveryRemaining => Phase == MantisGrabPhase.Recovering ? timer : 0f;
        public float WindUpRemaining => Phase == MantisGrabPhase.WindUp ? timer : 0f;
        /// <summary>0 to 1. The victim is freed at 1.</summary>
        public float EscapeProgress { get; private set; }
        /// <summary>The hold lasts long enough for mashing alone to break it. The default forelegs' 0.5 s hold does not.</summary>
        public bool CanBeMashedOut => tuning.CanMashOut(holdSeconds);

        /// <summary>Swaps the parts behind its stats and returns to Ready. Use between lives, not mid-hold.</summary>
        public void SetBuild(PartBuild build)
        {
            canGrab = build != null && build.HasAbility(PartAbility.Grab) && build.AbilitySeconds(PartAbility.Grab) > 0f;
            holdSeconds = canGrab ? build.AbilitySeconds(PartAbility.Grab) : 0f;
            slowMiss = build != null && build.HasDrawback(PartDrawback.SlowMissRecovery);
            breaksOnHit = build != null && build.HasDrawback(PartDrawback.GrabBreaksOnHit);
            strikeScale = PartStrikeScale.For(build, false);
            Phase = MantisGrabPhase.Ready;
            VictimId = NoVictim;
            LastVictimId = NoVictim;
            LastRelease = MantisGrabRelease.None;
            timer = 0f;
            holdRemaining = 0f;
            EscapeProgress = 0f;
            mashLockout = 0f;
            immunityRemaining = 0f;
            immuneVictimId = NoVictim;
        }

        /// <summary>
        /// Starts the wind-up. <paramref name="ambushReady"/> is <see cref="MantisCamouflage.IsFullyCamouflaged"/> read before
        /// the camouflage is broken; it shortens the wind-up. False when the build cannot grab or the grab is busy or cooling down.
        /// </summary>
        public bool TryBegin(bool ambushReady)
        {
            if (!CanStart)
            {
                if (IsBusy) grabRepeated = true;
                return false;
            }
            grabRepeated = false;
            Phase = MantisGrabPhase.WindUp;
            timer = ambushReady ? tuning.AmbushWindUpSeconds : tuning.WindUpSeconds;
            return true;
        }

        public bool IsRegrabImmune(int victimId) => immunityRemaining > 0f && victimId == immuneVictimId;

        public MantisGrabTick Tick(float deltaTime)
        {
            if (!MantisMath.IsValidDelta(deltaTime)) return Idle;

            if (immunityRemaining > 0f)
            {
                immunityRemaining -= deltaTime;
                if (immunityRemaining <= 0f)
                {
                    immunityRemaining = 0f;
                    immuneVictimId = NoVictim;
                }
            }

            switch (Phase)
            {
                case MantisGrabPhase.WindUp:
                    timer -= deltaTime;
                    if (timer <= 0f)
                    {
                        timer = 0f;
                        Phase = MantisGrabPhase.Resolving;
                    }
                    return new MantisGrabTick(0f, NoVictim, Phase == MantisGrabPhase.Resolving, false, MantisGrabRelease.None);
                case MantisGrabPhase.Resolving:
                    return new MantisGrabTick(0f, NoVictim, true, false, MantisGrabRelease.None);
                case MantisGrabPhase.Recovering:
                    timer -= deltaTime;
                    if (timer <= 0f)
                    {
                        timer = 0f;
                        Phase = MantisGrabPhase.Ready;
                    }
                    return Idle;
                case MantisGrabPhase.Holding:
                    return TickHold(deltaTime);
                default:
                    return Idle;
            }
        }

        /// <summary>
        /// Settles the grab against the candidate the host found when <see cref="MantisGrabPhase.Resolving"/> began.
        /// Reuses <see cref="PvpStrikeRules"/> for legality and <see cref="BugCombatant"/> for the target's state.
        /// A miss starts the miss recovery (longer with Slow Miss Recovery forelegs). A latch on a
        /// <paramref name="defenderPerched"/> dragonfly kills (<see cref="PerchAmbushRule"/>).
        /// </summary>
        public MantisGrabResult Resolve(
            in BugCombatant attacker, in BugCombatant defender, float distance, PvpCombatConfig config, bool defenderPerched = false)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (Phase != MantisGrabPhase.Resolving) return default;

            MantisGrabMiss miss = FindMiss(attacker, defender, distance, config, out StageCombatTuning stage);
            if (miss != MantisGrabMiss.None) return Miss(miss);

            float bite = stage.AttackDamage * strikeScale.Damage;
            float latch = PerchAmbushRule.LatchDamage(defenderPerched, tuning.LatchDamageFraction * bite, defender.Vitality);
            if (latch > defender.Vitality) latch = defender.Vitality;
            float budget = defender.Vitality - latch;

            VictimId = defender.Id;
            LastVictimId = defender.Id;
            EscapeProgress = 0f;
            mashLockout = 0f;
            if (budget <= 0f)
            {
                Release(MantisGrabRelease.VictimKilled);
                return new MantisGrabResult(true, true, MantisGrabMiss.None, defender.Id, latch, true, holdSeconds);
            }

            damagePerSecond = tuning.HoldDamageFractionPerSecond * bite;
            victimBudget = budget;
            holdRemaining = holdSeconds;
            Phase = MantisGrabPhase.Holding;
            return new MantisGrabResult(true, true, MantisGrabMiss.None, defender.Id, latch, false, holdSeconds);
        }

        /// <summary>The host found nobody at the end of the wind-up.</summary>
        public MantisGrabResult ResolveNoTarget()
        {
            return Phase == MantisGrabPhase.Resolving ? Miss(MantisGrabMiss.NoTarget) : default;
        }

        /// <summary>
        /// The victim pressed the escape input. Counted only while holding and at least
        /// <see cref="MantisGrabTuning.MashMinIntervalSeconds"/> after the last counted press. Returns true when it counted.
        /// </summary>
        public bool RegisterMash()
        {
            if (!IsHolding || mashLockout > 0f) return false;
            mashLockout = tuning.MashMinIntervalSeconds;
            EscapeProgress += tuning.MashProgressPerPress;
            if (EscapeProgress >= 1f) Release(MantisGrabRelease.MashEscape);
            return true;
        }

        /// <summary>
        /// The victim dashed. The host must first check the victim really had a dash charge; this only applies the progress.
        /// Returns true while holding.
        /// </summary>
        public bool RegisterDash()
        {
            if (!IsHolding) return false;
            EscapeProgress += tuning.DashEscapeProgress;
            if (EscapeProgress >= 1f) Release(MantisGrabRelease.DashEscape);
            return true;
        }

        /// <summary>
        /// The mantis chose to let go. Ends like a hold that ran out, except that a victim already breaking free gets the
        /// re-grab immunity of an escape. False when nothing is held, or within <see cref="LetGoGuardSeconds"/> of the hold's
        /// start: that press was meant for the wind-up.
        /// </summary>
        public bool LetGo()
        {
            if (!IsHolding || holdSeconds - holdRemaining < LetGoGuardSeconds) return false;
            Release(MantisGrabRelease.Expired);
            return true;
        }

        /// <summary>
        /// The grab was pressed again by a player who saw the hold: lets go. Refused within <see cref="LetGoGuardSeconds"/>
        /// of the hold's start, and for the rest of a hold once a press came too early (in the wind-up or that guard): that
        /// is someone hammering the button to catch the prey, who must not drop it by the next press.
        /// </summary>
        public bool LetGoByGrabPress()
        {
            if (!IsHolding) return false;
            if (holdSeconds - holdRemaining < LetGoGuardSeconds) grabRepeated = true;
            return !grabRepeated && LetGo();
        }

        /// <summary>A Dust Burst reached the mantis. Breaks the hold at once. False when nothing is held.</summary>
        public bool BreakByDust()
        {
            if (!IsHolding) return false;
            Release(MantisGrabRelease.DustBurst);
            return true;
        }

        /// <summary>
        /// True when <paramref name="cloud"/> is hanging around the mantis and is not the mantis's own or its family's.
        /// The host calls this for each live cloud and then <see cref="BreakByDust"/>.
        /// </summary>
        public static bool DustReaches(DustCloud cloud, Vector3 mantisPosition, int mantisId, int mantisLineage)
        {
            return cloud != null && cloud.Contains(mantisPosition) && cloud.Affects(mantisId, mantisLineage);
        }

        /// <summary>The mantis took damage. Breaks the hold only for forelegs with <see cref="PartDrawback.GrabBreaksOnHit"/>.</summary>
        public bool NotifyMantisHit()
        {
            if (!IsHolding || !breaksOnHit) return false;
            Release(MantisGrabRelease.MantisHit);
            return true;
        }

        /// <summary>The victim lost vitality to something else. The hold never deals more than what is left.</summary>
        public void NotifyVictimVitality(float vitality)
        {
            if (!IsHolding || float.IsNaN(vitality)) return;
            if (vitality < victimBudget) victimBudget = vitality < 0f ? 0f : vitality;
        }

        /// <summary>
        /// The host ended the grab: the victim left or died elsewhere, the mantis died mid-wind-up, or the round ended.
        /// A wind-up or an unresolved grab is dropped as a miss so the phase can never stay stuck.
        /// </summary>
        public bool Cancel()
        {
            if (IsHolding)
            {
                Release(MantisGrabRelease.Cancelled);
                return true;
            }
            if (Phase != MantisGrabPhase.WindUp && Phase != MantisGrabPhase.Resolving) return false;
            Miss(MantisGrabMiss.NoTarget);
            return true;
        }

        private MantisGrabTick TickHold(float deltaTime)
        {
            if (mashLockout > 0f)
            {
                mashLockout -= deltaTime;
                if (mashLockout < 0f) mashLockout = 0f;
            }

            float step = deltaTime < holdRemaining ? deltaTime : holdRemaining;
            float damage = damagePerSecond * step;
            if (damage > victimBudget) damage = victimBudget;
            victimBudget -= damage;
            holdRemaining -= deltaTime;

            int victim = VictimId;
            if (victimBudget <= 0f)
            {
                Release(MantisGrabRelease.VictimKilled);
                return new MantisGrabTick(damage, victim, false, true, MantisGrabRelease.VictimKilled);
            }

            if (holdRemaining <= 0f)
            {
                Release(MantisGrabRelease.Expired);
                return new MantisGrabTick(damage, victim, false, true, MantisGrabRelease.Expired);
            }

            return new MantisGrabTick(damage, victim, false, false, MantisGrabRelease.None);
        }

        private void Release(MantisGrabRelease reason)
        {
            LastRelease = reason;
            LastVictimId = VictimId;
            if (reason == MantisGrabRelease.MashEscape || reason == MantisGrabRelease.DashEscape
                || reason == MantisGrabRelease.DustBurst
                || (reason == MantisGrabRelease.Expired && holdRemaining > 0f && EscapeProgress > 0f))
            {
                immuneVictimId = VictimId;
                immunityRemaining = tuning.RegrabImmunitySeconds;
            }

            VictimId = NoVictim;
            holdRemaining = 0f;
            EscapeProgress = 0f;
            timer = tuning.ReleaseRecoverySeconds;
            Phase = timer > 0f ? MantisGrabPhase.Recovering : MantisGrabPhase.Ready;
        }

        private MantisGrabResult Miss(MantisGrabMiss reason)
        {
            float recovery = tuning.MissRecoverySeconds * (slowMiss ? tuning.SlowMissRecoveryScale : 1f);
            timer = recovery;
            Phase = recovery > 0f ? MantisGrabPhase.Recovering : MantisGrabPhase.Ready;
            return new MantisGrabResult(true, false, reason, NoVictim, 0f, false, 0f);
        }

        private MantisGrabMiss FindMiss(
            in BugCombatant attacker, in BugCombatant defender, float distance, PvpCombatConfig config, out StageCombatTuning stage)
        {
            stage = null;
            if (float.IsNaN(distance) || float.IsInfinity(distance)) return MantisGrabMiss.Invalid;
            if (distance < 0f) distance = 0f;

            if (attacker.Id == defender.Id) return MantisGrabMiss.Invalid;
            if (!attacker.IsAlive || !(attacker.Vitality > 0f)) return MantisGrabMiss.AttackerUnable;
            if (!defender.IsAlive || !(defender.Vitality > 0f)) return MantisGrabMiss.TargetDead;
            if (attacker.SpawnProtectionRemaining > 0f || defender.SpawnProtectionRemaining > 0f)
                return MantisGrabMiss.Protected;
            if (attacker.LineageId != 0 && attacker.LineageId == defender.LineageId) return MantisGrabMiss.LineageImmune;
            if (!PvpStrikeRules.IsLegalMatchup(attacker.Species, defender.Species, config)) return MantisGrabMiss.IllegalMatchup;
            if (IsRegrabImmune(defender.Id)) return MantisGrabMiss.RegrabImmune;

            if (!config.TryGetTuning(attacker.Species, out SpeciesCombatTuning tuningRow)
                || !tuningRow.TryGetStage(attacker.Stage, out stage))
                return MantisGrabMiss.Invalid;

            float attackerSize = PvpStrikeRules.SizePower(config, attacker);
            float defenderSize = PvpStrikeRules.SizePower(config, defender);
            if (!(attackerSize > 0f) || !(defenderSize > 0f)) return MantisGrabMiss.Invalid;
            if (defenderSize > attackerSize * (1f + tuning.SizeTolerance)) return MantisGrabMiss.TooLarge;
            if (distance > tuning.GrabRange * strikeScale.Reach) return MantisGrabMiss.OutOfRange;
            if (defender.EvasionRemaining > 0f) return MantisGrabMiss.Evading;
            if (defender.AbsorbsIncoming) return MantisGrabMiss.Absorbed;
            return MantisGrabMiss.None;
        }
    }
}
